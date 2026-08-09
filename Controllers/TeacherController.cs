using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITeacherContextService _teacherContext;

    public TeacherController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ITeacherContextService teacherContext)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _teacherContext = teacherContext;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null)
        {
            return Forbid();
        }

        var user = await _userManager.GetUserAsync(User);
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacher.Id);
        var classIds = assignments.Select(a => a.ClassId).Distinct().ToList();
        var subjectIds = assignments.Select(a => a.SubjectId).Distinct().ToList();

        var studentCount = classIds.Count == 0
            ? 0
            : await _context.Students.CountAsync(s =>
                classIds.Contains(s.ClassId) && s.Status == RecordStatus.Active);

        var upcomingExams = await _context.Assessments.CountAsync(a =>
            a.Status == RecordStatus.Active
            && classIds.Contains(a.ClassId)
            && subjectIds.Contains(a.SubjectId)
            && a.AssessmentDate >= DateTime.Today);

        var pendingMarks = await _context.Assessments.CountAsync(a =>
            classIds.Contains(a.ClassId)
            && subjectIds.Contains(a.SubjectId)
            && (a.MarksWorkflowStatus == ExamWorkflowStatuses.Draft
                || a.MarksWorkflowStatus == ExamWorkflowStatuses.ChangesRequested));

        var studentCounts = await _context.Students
            .Where(s => classIds.Contains(s.ClassId) && s.Status == RecordStatus.Active)
            .GroupBy(s => s.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count);

        var assignmentRows = assignments.Select(a => new TeacherAssignmentRowViewModel
        {
            AssignmentId = a.Id,
            ClassId = a.ClassId,
            SubjectId = a.SubjectId,
            ClassName = a.Class?.Name ?? "-",
            Section = a.Class?.Section,
            SubjectName = a.Subject?.Name ?? "-",
            AcademicYear = a.AcademicYear,
            Room = a.Room,
            PeriodsPerWeek = a.PeriodsPerWeek,
            StudentCount = studentCounts.TryGetValue(a.ClassId, out var c) ? c : 0
        }).ToList();

        var recentStudents = await _teacherContext.QueryAssignedStudents(teacher.Id)
            .OrderBy(s => s.Class!.Name)
            .ThenBy(s => s.RollNumber)
            .Take(8)
            .Select(s => new TeacherStudentRowViewModel
            {
                StudentId = s.Id,
                RollNumber = s.RollNumber,
                FullName = s.FirstName + " " + s.LastName,
                ClassName = s.Class == null
                    ? "-"
                    : (string.IsNullOrEmpty(s.Class.Section) ? s.Class.Name : s.Class.Name + " - " + s.Class.Section),
                Gender = s.Gender,
                Status = s.Status,
                GuardianName = s.GuardianName,
                GuardianPhone = s.GuardianPhone
            })
            .ToListAsync();

        var academicYear = assignments
            .Select(a => a.AcademicYear)
            .FirstOrDefault(y => !string.IsNullOrWhiteSpace(y))
            ?? $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}";

        var model = new TeacherDashboardViewModel
        {
            TeacherId = teacher.Id,
            FullName = teacher.FullName,
            FirstName = teacher.FirstName,
            LastName = teacher.LastName,
            EmployeeCode = teacher.EmployeeCode,
            Gender = teacher.Gender,
            Department = teacher.Department,
            Designation = teacher.Designation,
            Email = teacher.Email,
            Phone = teacher.Phone,
            Address = teacher.Address,
            JoiningDate = teacher.JoiningDate,
            UserName = teacher.UserName ?? user?.UserName ?? "-",
            AccountStatus = RecordStatus.IsActive(teacher.Status) ? "Active" : "Inactive",
            AcademicYear = academicYear,
            LastLoginAt = user?.LastLoginAt,
            AssignedClassesCount = classIds.Count,
            AssignedSubjectsCount = subjectIds.Count,
            TotalStudents = studentCount,
            UpcomingExams = upcomingExams,
            PendingMarksSubmission = pendingMarks,
            Assignments = assignmentRows,
            RecentStudents = recentStudents
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> MyClasses(string? search)
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null)
        {
            return Forbid();
        }

        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacher.Id);
        var classIds = assignments.Select(a => a.ClassId).Distinct().ToList();
        var studentCounts = await _context.Students
            .Where(s => classIds.Contains(s.ClassId) && s.Status == RecordStatus.Active)
            .GroupBy(s => s.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count);

        var rows = assignments.Select(a => new TeacherAssignmentRowViewModel
        {
            AssignmentId = a.Id,
            ClassId = a.ClassId,
            SubjectId = a.SubjectId,
            ClassName = a.Class?.Name ?? "-",
            Section = a.Class?.Section,
            SubjectName = a.Subject?.Name ?? "-",
            AcademicYear = a.AcademicYear,
            Room = a.Room,
            PeriodsPerWeek = a.PeriodsPerWeek,
            StudentCount = studentCounts.TryGetValue(a.ClassId, out var c) ? c : 0
        }).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows.Where(r =>
                r.ClassName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.SubjectName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (r.Section != null && r.Section.Contains(term, StringComparison.OrdinalIgnoreCase))
                || r.AcademicYear.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        ViewBag.Search = search;
        return View(rows.ToList());
    }

    [HttpGet]
    public async Task<IActionResult> AssignedSubjects(string? search)
    {
        var result = await MyClasses(search);
        if (result is ViewResult viewResult)
        {
            viewResult.ViewName = "MyClasses";
        }

        return result;
    }

    [HttpGet]
    public async Task<IActionResult> Students(string? search, int? classId)
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null)
        {
            return Forbid();
        }

        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacher.Id);
        var allowedClassIds = assignments.Select(a => a.ClassId).Distinct().ToList();

        var query = _teacherContext.QueryAssignedStudents(teacher.Id);
        if (classId.HasValue)
        {
            if (!allowedClassIds.Contains(classId.Value))
            {
                return Forbid();
            }

            query = query.Where(s => s.ClassId == classId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.FirstName.Contains(term)
                || s.LastName.Contains(term)
                || s.RollNumber.Contains(term)
                || (s.GuardianName != null && s.GuardianName.Contains(term)));
        }

        var students = await query
            .OrderBy(s => s.Class!.Name)
            .ThenBy(s => s.RollNumber)
            .Select(s => new TeacherStudentRowViewModel
            {
                StudentId = s.Id,
                RollNumber = s.RollNumber,
                FullName = s.FirstName + " " + s.LastName,
                ClassName = s.Class == null
                    ? "-"
                    : (string.IsNullOrEmpty(s.Class.Section) ? s.Class.Name : s.Class.Name + " - " + s.Class.Section),
                Gender = s.Gender,
                Status = s.Status,
                GuardianName = s.GuardianName,
                GuardianPhone = s.GuardianPhone
            })
            .ToListAsync();

        ViewBag.Search = search;
        ViewBag.ClassId = classId;
        ViewBag.Classes = assignments
            .GroupBy(a => a.ClassId)
            .Select(g => g.First())
            .OrderBy(a => a.Class!.Name)
            .Select(a => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            {
                Value = a.ClassId.ToString(),
                Text = string.IsNullOrEmpty(a.Class?.Section)
                    ? (a.Class?.Name ?? "-")
                    : $"{a.Class!.Name} - {a.Class.Section}",
                Selected = classId == a.ClassId
            })
            .ToList();

        return View(students);
    }

    [HttpGet]
    public async Task<IActionResult> StudentProfile(int id)
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null)
        {
            return Forbid();
        }

        var allowed = await _teacherContext.QueryAssignedStudents(teacher.Id)
            .AnyAsync(s => s.Id == id);
        if (!allowed)
        {
            return Forbid();
        }

        var student = await _context.Students
            .AsNoTracking()
            .Include(s => s.Class)
            .Include(s => s.StudentSubjects)
                .ThenInclude(ss => ss.Subject)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        return View(student);
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var teacher = await _teacherContext.GetCurrentTeacherAsync(User);
        if (teacher is null)
        {
            return Forbid();
        }

        var user = await _userManager.GetUserAsync(User);
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacher.Id);
        var model = new TeacherProfileViewModel
        {
            FullName = teacher.FullName,
            EmployeeCode = teacher.EmployeeCode,
            Department = teacher.Department,
            Designation = teacher.Designation,
            Email = teacher.Email,
            Phone = teacher.Phone,
            Address = teacher.Address,
            Gender = teacher.Gender,
            JoiningDate = teacher.JoiningDate,
            Status = teacher.Status,
            UserName = teacher.UserName ?? user?.UserName ?? "-",
            LastLoginAt = user?.LastLoginAt,
            Assignments = assignments.Select(a => new TeacherAssignmentRowViewModel
            {
                AssignmentId = a.Id,
                ClassName = a.Class?.Name ?? "-",
                Section = a.Class?.Section,
                SubjectName = a.Subject?.Name ?? "-",
                AcademicYear = a.AcademicYear,
                Room = a.Room,
                PeriodsPerWeek = a.PeriodsPerWeek
            }).ToList()
        };
        return View(model);
    }

    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        user.MustChangePassword = false;
        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpGet]
    public IActionResult ComingSoon(string feature)
    {
        ViewData["Title"] = feature ?? "Coming Soon";
        ViewBag.Feature = feature ?? "This module";
        return View();
    }
}

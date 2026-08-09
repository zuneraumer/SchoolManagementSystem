using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Student")]
public class StudentController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public StudentController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return Forbid();
        }

        var user = await _userManager.GetUserAsync(User);
        var (overall, grade, markRows) = BuildResults(student);

        var model = new StudentDashboardViewModel
        {
            StudentId = student.Id,
            FullName = student.FullName,
            RollNumber = student.RollNumber,
            Email = student.Email,
            Phone = student.Phone,
            ClassName = FormatClassName(student),
            AccountStatus = RecordStatus.IsActive(student.Status) ? "Active" : "Inactive",
            UserName = student.UserName ?? user?.UserName ?? "-",
            LastLoginAt = user?.LastLoginAt,
            Subjects = student.StudentSubjects
                .Select(ss => ss.Subject?.Name)
                .Where(n => !string.IsNullOrEmpty(n))
                .Cast<string>()
                .OrderBy(n => n)
                .ToList(),
            OverallPercentage = overall,
            OverallGrade = grade,
            RecentMarks = markRows.Take(20).ToList()
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> OverallResult()
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return Forbid();
        }

        var (overall, grade, markRows) = BuildResults(student);
        var model = new StudentOverallResultViewModel
        {
            FullName = student.FullName,
            RollNumber = student.RollNumber,
            ClassName = FormatClassName(student),
            OverallPercentage = overall,
            OverallGrade = grade,
            AssessmentCount = markRows.Count,
            TotalObtained = markRows.Sum(m => m.ObtainedMarks),
            TotalMax = markRows.Sum(m => m.MaxMarks)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> AssessmentResults()
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return Forbid();
        }

        var (_, _, markRows) = BuildResults(student);
        var model = new StudentAssessmentResultsViewModel
        {
            FullName = student.FullName,
            Marks = markRows
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ChangePassword()
    {
        var user = await _userManager.GetUserAsync(User);
        ViewBag.MustChangePassword = user?.MustChangePassword == true;
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        ViewBag.MustChangePassword = user?.MustChangePassword == true;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (user is null)
        {
            return Challenge();
        }

        if (string.Equals(model.CurrentPassword, model.NewPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.NewPassword), "New password must be different from the current password.");
            return View(model);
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

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return null;
        }

        return await _context.Students
            .Include(s => s.Class)
            .Include(s => s.StudentSubjects)
                .ThenInclude(ss => ss.Subject)
            .Include(s => s.Marks)
                .ThenInclude(m => m.Subject)
            .Include(s => s.Marks)
                .ThenInclude(m => m.Assessment)
            .FirstOrDefaultAsync(s => s.IdentityUserId == user.Id);
    }

    private static string FormatClassName(Student student) =>
        student.Class is null
            ? "-"
            : string.IsNullOrEmpty(student.Class.Section)
                ? student.Class.Name
                : $"{student.Class.Name} - {student.Class.Section}";

    private static (decimal? OverallPercentage, string? OverallGrade, List<StudentMarkRowViewModel> Marks) BuildResults(Student student)
    {
        // Students/parents may only see published or locked results.
        var marks = student.Marks
            .Where(m => m.Assessment is null
                || ExamWorkflowStatuses.IsVisibleToStudents(m.Assessment.MarksWorkflowStatus))
            .Where(m => !m.IsNotApplicable)
            .OrderByDescending(m => m.ExamDate)
            .ThenByDescending(m => m.Id)
            .ToList();

        decimal? overall = null;
        string? grade = null;
        if (marks.Count > 0)
        {
            var countable = marks.Where(m => !m.IsExempted && !m.IsAbsent).ToList();
            var totalObtained = countable.Sum(m => m.ObtainedMarks);
            var totalMax = marks.Where(m => !m.IsExempted).Sum(m => m.Assessment?.MaxMarks ?? 0);
            if (totalMax > 0)
            {
                overall = GradeCalculator.CalculatePercentage(totalObtained, totalMax);
                grade = GradeCalculator.CalculateGrade(overall.Value);
            }
        }

        var rows = marks.Select(m => new StudentMarkRowViewModel
        {
            AssessmentName = m.ExamName ?? m.Assessment?.Name ?? "Assessment",
            SubjectName = m.Subject?.Name ?? "-",
            ObtainedMarks = m.ObtainedMarks,
            MaxMarks = m.Assessment?.MaxMarks ?? 0,
            Percentage = m.Percentage,
            Grade = m.Grade ?? "-",
            ExamDate = m.ExamDate
        }).ToList();

        return (overall, grade, rows);
    }
}


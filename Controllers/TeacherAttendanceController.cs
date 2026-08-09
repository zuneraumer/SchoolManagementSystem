using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherAttendanceController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ITeacherContextService _teacherContext;
    private readonly ITeacherAuditService _audit;

    public TeacherAttendanceController(
        ApplicationDbContext db,
        ITeacherContextService teacherContext,
        ITeacherAuditService audit)
    {
        _db = db;
        _teacherContext = teacherContext;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Mark(string? academicYear, DateTime? attendanceDate, int? classId, string? section, int? subjectId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        var model = await BuildMarkModelAsync(teacher.Id, academicYear, attendanceDate ?? DateTime.Today, classId, section, subjectId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Mark(MarkAttendanceSaveViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        if (model.ClassId <= 0 || model.SubjectId <= 0 || string.IsNullOrWhiteSpace(model.AcademicYear))
        {
            TempData["Error"] = "Please select academic year, class and subject.";
            return RedirectToAction(nameof(Mark), new
            {
                academicYear = model.AcademicYear,
                attendanceDate = model.AttendanceDate.ToString("yyyy-MM-dd"),
                classId = model.ClassId,
                section = model.Section,
                subjectId = model.SubjectId
            });
        }

        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, model.ClassId, model.SubjectId))
        {
            return Forbid();
        }

        if (model.Students.Count == 0)
        {
            TempData["Error"] = "No students found for attendance.";
            return RedirectToAction(nameof(Mark));
        }

        if (model.Submit && model.Students.Any(s => !AttendanceStatuses.IsValid(s.Status)))
        {
            TempData["Error"] = "Every student must have a valid attendance status before submission.";
            return RedirectToAction(nameof(Mark), new
            {
                academicYear = model.AcademicYear,
                attendanceDate = model.AttendanceDate.ToString("yyyy-MM-dd"),
                classId = model.ClassId,
                section = model.Section,
                subjectId = model.SubjectId
            });
        }

        var date = model.AttendanceDate.Date;
        var section = string.IsNullOrWhiteSpace(model.Section) ? null : model.Section.Trim();
        var schoolClass = await _db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == model.ClassId);
        section ??= schoolClass?.Section;

        var session = await _db.TeacherAttendanceSessions
            .Include(s => s.Records)
            .FirstOrDefaultAsync(s =>
                !s.IsDeleted
                && s.TeacherId == teacher.Id
                && s.AttendanceDate == date
                && s.ClassId == model.ClassId
                && s.SubjectId == model.SubjectId
                && s.Section == section);

        if (session?.IsLocked == true)
        {
            TempData["Error"] = "Attendance is locked and cannot be edited.";
            return RedirectToAction(nameof(Details), new { id = session.Id });
        }

        var actor = User.Identity?.Name;
        if (session is null)
        {
            session = new TeacherAttendanceSession
            {
                AcademicYear = model.AcademicYear.Trim(),
                AttendanceDate = date,
                TeacherId = teacher.Id,
                ClassId = model.ClassId,
                Section = section,
                SubjectId = model.SubjectId,
                CreatedBy = actor,
                CreatedAt = DateTime.UtcNow
            };
            _db.TeacherAttendanceSessions.Add(session);
            await _db.SaveChangesAsync();
        }
        else
        {
            session.AcademicYear = model.AcademicYear.Trim();
            session.ModifiedBy = actor;
            session.ModifiedAt = DateTime.UtcNow;
            _db.TeacherAttendanceRecords.RemoveRange(session.Records);
            await _db.SaveChangesAsync();
            session.Records.Clear();
        }

        foreach (var row in model.Students)
        {
            session.Records.Add(new TeacherAttendanceRecord
            {
                SessionId = session.Id,
                StudentId = row.StudentId,
                Status = AttendanceStatuses.IsValid(row.Status) ? row.Status : AttendanceStatuses.Present,
                Remarks = string.IsNullOrWhiteSpace(row.Remarks) ? null : row.Remarks.Trim()
            });
        }

        if (model.Submit)
        {
            session.IsSubmitted = true;
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync(teacher.Id,
            model.Submit ? "AttendanceSubmitted" : "AttendanceSaved",
            nameof(TeacherAttendanceSession),
            session.Id,
            $"Date={date:yyyy-MM-dd}; ClassId={model.ClassId}; SubjectId={model.SubjectId}",
            actor);

        TempData["Success"] = model.Submit
            ? "Attendance submitted successfully."
            : "Attendance draft saved successfully.";
        TempData["Info"] = "Attendance has already been marked for this class and subject.";

        return RedirectToAction(nameof(Mark), new
        {
            academicYear = session.AcademicYear,
            attendanceDate = session.AttendanceDate.ToString("yyyy-MM-dd"),
            classId = session.ClassId,
            section = session.Section,
            subjectId = session.SubjectId
        });
    }

    [HttpGet]
    public async Task<IActionResult> History(AttendanceHistoryFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        filter.DateFrom ??= DateTime.Today.AddDays(-30);
        filter.DateTo ??= DateTime.Today;
        filter.Page = filter.Page < 1 ? 1 : filter.Page;
        filter.PageSize = filter.PageSize is < 5 or > 100 ? 20 : filter.PageSize;

        await PopulateHistoryLookupsAsync(teacher.Id, filter);

        var query = _db.TeacherAttendanceSessions.AsNoTracking()
            .Include(s => s.Class)
            .Include(s => s.Subject)
            .Include(s => s.Records)
            .Where(s => !s.IsDeleted && s.TeacherId == teacher.Id);

        if (filter.DateFrom.HasValue) query = query.Where(s => s.AttendanceDate >= filter.DateFrom.Value.Date);
        if (filter.DateTo.HasValue) query = query.Where(s => s.AttendanceDate <= filter.DateTo.Value.Date);
        if (!string.IsNullOrWhiteSpace(filter.AcademicYear)) query = query.Where(s => s.AcademicYear == filter.AcademicYear);
        if (filter.ClassId.HasValue) query = query.Where(s => s.ClassId == filter.ClassId);
        if (!string.IsNullOrWhiteSpace(filter.Section)) query = query.Where(s => s.Section == filter.Section);
        if (filter.SubjectId.HasValue) query = query.Where(s => s.SubjectId == filter.SubjectId);
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = filter.Status == "Submitted"
                ? query.Where(s => s.IsSubmitted)
                : query.Where(s => !s.IsSubmitted);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(s =>
                (s.Class != null && s.Class.Name.Contains(term))
                || (s.Subject != null && s.Subject.Name.Contains(term))
                || (s.Section != null && s.Section.Contains(term)));
        }

        query = filter.Sort switch
        {
            "class" => query.OrderBy(s => s.Class!.Name).ThenByDescending(s => s.AttendanceDate),
            "subject" => query.OrderBy(s => s.Subject!.Name).ThenByDescending(s => s.AttendanceDate),
            _ => query.OrderByDescending(s => s.AttendanceDate).ThenBy(s => s.Class!.Name)
        };

        filter.TotalCount = await query.CountAsync();
        var sessions = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        filter.Rows = sessions.Select(s => new AttendanceHistoryRowViewModel
        {
            SessionId = s.Id,
            AttendanceDate = s.AttendanceDate,
            ClassName = s.Class?.Name ?? "-",
            Section = s.Section ?? s.Class?.Section,
            SubjectName = s.Subject?.Name ?? "-",
            TotalStudents = s.Records.Count,
            Present = s.Records.Count(r => r.Status == AttendanceStatuses.Present),
            Absent = s.Records.Count(r => r.Status == AttendanceStatuses.Absent),
            Late = s.Records.Count(r => r.Status == AttendanceStatuses.Late),
            Leave = s.Records.Count(r => r.Status == AttendanceStatuses.Leave),
            HalfDay = s.Records.Count(r => r.Status == AttendanceStatuses.HalfDay),
            Status = s.IsSubmitted ? "Submitted" : "Draft",
            IsLocked = s.IsLocked
        }).ToList();

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        var session = await LoadOwnedSessionAsync(teacher.Id, id);
        if (session is null) return NotFound();

        return View(MapDetails(session));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        var session = await LoadOwnedSessionAsync(teacher.Id, id);
        if (session is null) return NotFound();
        if (session.IsLocked)
        {
            TempData["Error"] = "Attendance is locked and cannot be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return RedirectToAction(nameof(Mark), new
        {
            academicYear = session.AcademicYear,
            attendanceDate = session.AttendanceDate.ToString("yyyy-MM-dd"),
            classId = session.ClassId,
            section = session.Section,
            subjectId = session.SubjectId
        });
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var session = await LoadOwnedSessionAsync(teacher.Id, id);
        if (session is null) return NotFound();
        return View(MapDetails(session));
    }

    [HttpGet]
    public async Task<IActionResult> Report(AttendanceReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        filter.DateFrom ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        filter.DateTo ??= DateTime.Today;
        filter.AcademicYear ??= TeacherPortalDefaults.CurrentAcademicYear();
        await PopulateReportLookupsAsync(teacher.Id, filter);

        if (!string.Equals(Request.Query["run"], "1", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(Request.Query["export"], "csv", StringComparison.OrdinalIgnoreCase))
        {
            return View(filter);
        }

        if (filter.ClassId.HasValue && filter.SubjectId.HasValue
            && !await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, filter.ClassId.Value, filter.SubjectId.Value))
        {
            return Forbid();
        }

        filter.Rows = await BuildReportRowsAsync(teacher.Id, filter);

        if (string.Equals(Request.Query["export"], "csv", StringComparison.OrdinalIgnoreCase))
        {
            return File(Encoding.UTF8.GetBytes(ToCsv(filter.Rows)), "text/csv", $"attendance-report-{DateTime.Today:yyyyMMdd}.csv");
        }

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> ReportPrint(AttendanceReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        filter.DateFrom ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        filter.DateTo ??= DateTime.Today;
        filter.Rows = await BuildReportRowsAsync(teacher.Id, filter);
        return View(filter);
    }

    private async Task<MarkAttendanceFilterViewModel> BuildMarkModelAsync(
        int teacherId, string? academicYear, DateTime date, int? classId, string? section, int? subjectId)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        var years = assignments.Select(a => a.AcademicYear).Where(y => !string.IsNullOrWhiteSpace(y)).Distinct().OrderByDescending(y => y).ToList();
        if (years.Count == 0) years.Add(TeacherPortalDefaults.CurrentAcademicYear());

        var model = new MarkAttendanceFilterViewModel
        {
            AcademicYear = string.IsNullOrWhiteSpace(academicYear) ? (years.FirstOrDefault() ?? TeacherPortalDefaults.CurrentAcademicYear()) : academicYear!,
            AttendanceDate = date.Date,
            ClassId = classId,
            Section = section,
            SubjectId = subjectId,
            AcademicYears = years.Select(y => new SelectListItem(y, y, y == (academicYear ?? years.First()))).ToList(),
            Classes = assignments
                .GroupBy(a => a.ClassId)
                .Select(g => g.First())
                .OrderBy(a => a.Class!.Name)
                .Select(a => new SelectListItem(
                    TeacherAuthorization.FormatClass(a.Class),
                    a.ClassId.ToString(),
                    classId == a.ClassId))
                .ToList()
        };

        if (classId.HasValue)
        {
            var classAssignments = assignments.Where(a => a.ClassId == classId.Value).ToList();
            var sections = classAssignments
                .Select(a => a.Class?.Section)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();
            model.Sections = sections.Select(s => new SelectListItem(s!, s, string.Equals(s, section, StringComparison.OrdinalIgnoreCase))).ToList();
            if (string.IsNullOrWhiteSpace(model.Section) && sections.Count == 1)
            {
                model.Section = sections[0];
            }

            model.Subjects = classAssignments
                .GroupBy(a => a.SubjectId)
                .Select(g => g.First())
                .OrderBy(a => a.Subject!.Name)
                .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), subjectId == a.SubjectId))
                .ToList();
        }

        if (classId.HasValue && subjectId.HasValue
            && await TeacherAuthorization.IsAssignedAsync(_db, teacherId, classId.Value, subjectId.Value))
        {
            var students = await _db.Students.AsNoTracking()
                .Where(s => s.ClassId == classId.Value && s.Status == RecordStatus.Active)
                .OrderBy(s => s.RollNumber)
                .Select(s => new MarkAttendanceStudentRow
                {
                    StudentId = s.Id,
                    RollNumber = s.RollNumber,
                    FullName = s.FirstName + " " + s.LastName,
                    Status = AttendanceStatuses.Present
                })
                .ToListAsync();

            var resolvedSection = string.IsNullOrWhiteSpace(model.Section)
                ? (await _db.Classes.AsNoTracking().Where(c => c.Id == classId).Select(c => c.Section).FirstOrDefaultAsync())
                : model.Section;

            var session = await _db.TeacherAttendanceSessions.AsNoTracking()
                .Include(s => s.Records)
                .FirstOrDefaultAsync(s =>
                    !s.IsDeleted
                    && s.TeacherId == teacherId
                    && s.AttendanceDate == date.Date
                    && s.ClassId == classId.Value
                    && s.SubjectId == subjectId.Value
                    && s.Section == resolvedSection);

            if (session is not null)
            {
                model.SessionId = session.Id;
                model.ExistingLoaded = true;
                model.IsSubmitted = session.IsSubmitted;
                model.IsLocked = session.IsLocked;
                var map = session.Records.ToDictionary(r => r.StudentId);
                foreach (var row in students)
                {
                    if (map.TryGetValue(row.StudentId, out var rec))
                    {
                        row.Status = rec.Status;
                        row.Remarks = rec.Remarks;
                    }
                }
            }

            model.Students = students;
        }

        return model;
    }

    private async Task PopulateHistoryLookupsAsync(int teacherId, AttendanceHistoryFilterViewModel filter)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        filter.AcademicYears = assignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y)
            .Select(y => new SelectListItem(y, y, y == filter.AcademicYear)).ToList();
        filter.Classes = assignments.GroupBy(a => a.ClassId).Select(g => g.First())
            .Select(a => new SelectListItem(TeacherAuthorization.FormatClass(a.Class), a.ClassId.ToString(), a.ClassId == filter.ClassId)).ToList();
        filter.Subjects = assignments.GroupBy(a => a.SubjectId).Select(g => g.First())
            .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), a.SubjectId == filter.SubjectId)).ToList();
    }

    private async Task PopulateReportLookupsAsync(int teacherId, AttendanceReportFilterViewModel filter)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        filter.AcademicYears = assignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y)
            .Select(y => new SelectListItem(y, y, y == filter.AcademicYear)).ToList();
        filter.Classes = assignments.GroupBy(a => a.ClassId).Select(g => g.First())
            .Select(a => new SelectListItem(TeacherAuthorization.FormatClass(a.Class), a.ClassId.ToString(), a.ClassId == filter.ClassId)).ToList();
        filter.Subjects = assignments.GroupBy(a => a.SubjectId).Select(g => g.First())
            .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), a.SubjectId == filter.SubjectId)).ToList();

        var classIds = assignments.Select(a => a.ClassId).Distinct().ToList();
        filter.Students = await _db.Students.AsNoTracking()
            .Where(s => classIds.Contains(s.ClassId) && s.Status == RecordStatus.Active)
            .OrderBy(s => s.RollNumber)
            .Select(s => new SelectListItem(s.FirstName + " " + s.LastName + " (" + s.RollNumber + ")", s.Id.ToString(), s.Id == filter.StudentId))
            .ToListAsync();
    }

    private async Task<List<AttendanceReportRowViewModel>> BuildReportRowsAsync(int teacherId, AttendanceReportFilterViewModel filter)
    {
        var from = (filter.DateFrom ?? DateTime.Today.AddDays(-30)).Date;
        var to = (filter.DateTo ?? DateTime.Today).Date;

        var query = _db.TeacherAttendanceRecords.AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.Session)!.ThenInclude(s => s!.Class)
            .Include(r => r.Session)!.ThenInclude(s => s!.Subject)
            .Where(r => r.Session != null
                && !r.Session.IsDeleted
                && r.Session.TeacherId == teacherId
                && r.Session.AttendanceDate >= from
                && r.Session.AttendanceDate <= to);

        if (!string.IsNullOrWhiteSpace(filter.AcademicYear))
            query = query.Where(r => r.Session!.AcademicYear == filter.AcademicYear);
        if (filter.ClassId.HasValue)
            query = query.Where(r => r.Session!.ClassId == filter.ClassId);
        if (!string.IsNullOrWhiteSpace(filter.Section))
            query = query.Where(r => r.Session!.Section == filter.Section);
        if (filter.SubjectId.HasValue)
            query = query.Where(r => r.Session!.SubjectId == filter.SubjectId);
        if (filter.StudentId.HasValue)
            query = query.Where(r => r.StudentId == filter.StudentId);
        if (!string.IsNullOrWhiteSpace(filter.AttendanceStatus))
            query = query.Where(r => r.Status == filter.AttendanceStatus);

        var records = await query.ToListAsync();

        IEnumerable<IGrouping<string, TeacherAttendanceRecord>> groups = filter.ReportType switch
        {
            "Student" => records.GroupBy(r => $"{r.Student?.RollNumber}|{r.Student?.FullName}"),
            "Class" => records.GroupBy(r => TeacherAuthorization.FormatClass(r.Session?.Class)),
            "Subject" => records.GroupBy(r => r.Session?.Subject?.Name ?? "-"),
            "Monthly" => records.GroupBy(r => r.Session!.AttendanceDate.ToString("yyyy-MM")),
            _ => records.GroupBy(r => r.Session!.AttendanceDate.ToString("yyyy-MM-dd"))
        };

        return groups.Select(g =>
        {
            var present = g.Count(x => x.Status == AttendanceStatuses.Present || x.Status == AttendanceStatuses.Late || x.Status == AttendanceStatuses.HalfDay);
            var working = g.Select(x => x.Session!.AttendanceDate).Distinct().Count();
            if (filter.ReportType is "Student" or "Class" or "Subject")
            {
                working = g.Select(x => new { x.Session!.AttendanceDate, x.StudentId }).Distinct().Count();
                // For student-wise: working days = distinct dates with a record
                working = g.Select(x => x.Session!.AttendanceDate).Distinct().Count();
            }

            var first = g.First();
            return new AttendanceReportRowViewModel
            {
                GroupLabel = g.Key,
                StudentName = filter.ReportType == "Student" ? first.Student?.FullName : null,
                RollNumber = filter.ReportType == "Student" ? first.Student?.RollNumber : null,
                WorkingDays = working,
                Present = g.Count(x => x.Status == AttendanceStatuses.Present),
                Absent = g.Count(x => x.Status == AttendanceStatuses.Absent),
                Late = g.Count(x => x.Status == AttendanceStatuses.Late),
                Leave = g.Count(x => x.Status == AttendanceStatuses.Leave),
                HalfDay = g.Count(x => x.Status == AttendanceStatuses.HalfDay),
                AttendancePercentage = working == 0 ? 0 : Math.Round(present * 100m / working, 2)
            };
        }).OrderBy(r => r.GroupLabel).ToList();
    }

    private static string ToCsv(IEnumerable<AttendanceReportRowViewModel> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Group,Student,RollNo,WorkingDays,Present,Absent,Late,Leave,HalfDay,Attendance%");
        foreach (var r in rows)
        {
            sb.AppendLine($"\"{r.GroupLabel}\",\"{r.StudentName}\",\"{r.RollNumber}\",{r.WorkingDays},{r.Present},{r.Absent},{r.Late},{r.Leave},{r.HalfDay},{r.AttendancePercentage}");
        }

        return sb.ToString();
    }

    private async Task<TeacherAttendanceSession?> LoadOwnedSessionAsync(int teacherId, int id) =>
        await _db.TeacherAttendanceSessions
            .Include(s => s.Class)
            .Include(s => s.Subject)
            .Include(s => s.Records).ThenInclude(r => r.Student)
            .FirstOrDefaultAsync(s => s.Id == id && s.TeacherId == teacherId && !s.IsDeleted);

    private static AttendanceSessionDetailsViewModel MapDetails(TeacherAttendanceSession session) => new()
    {
        SessionId = session.Id,
        AttendanceDate = session.AttendanceDate,
        AcademicYear = session.AcademicYear,
        ClassName = session.Class?.Name ?? "-",
        Section = session.Section ?? session.Class?.Section,
        SubjectName = session.Subject?.Name ?? "-",
        IsSubmitted = session.IsSubmitted,
        IsLocked = session.IsLocked,
        Students = session.Records
            .OrderBy(r => r.Student?.RollNumber)
            .Select(r => new MarkAttendanceStudentRow
            {
                StudentId = r.StudentId,
                RollNumber = r.Student?.RollNumber ?? "-",
                FullName = r.Student?.FullName ?? "-",
                Status = r.Status,
                Remarks = r.Remarks
            }).ToList()
    };

    private async Task<Teacher?> RequireTeacherAsync() => await _teacherContext.GetCurrentTeacherAsync(User);
}

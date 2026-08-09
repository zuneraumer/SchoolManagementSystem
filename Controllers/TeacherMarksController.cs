using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherMarksController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ITeacherContextService _teacherContext;
    private readonly IGradeService _grades;
    private readonly ITeacherAuditService _audit;

    public TeacherMarksController(
        ApplicationDbContext db,
        ITeacherContextService teacherContext,
        IGradeService grades,
        ITeacherAuditService audit)
    {
        _db = db;
        _teacherContext = teacherContext;
        _grades = grades;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Entry(TeacherMarksEntryFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        await FillFilterAsync(teacher.Id, filter);

        if (filter.AssessmentId.HasValue && filter.ClassId.HasValue && filter.SubjectId.HasValue)
        {
            if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, filter.ClassId.Value, filter.SubjectId.Value))
                return Forbid();

            var assessment = await _db.Assessments.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == filter.AssessmentId.Value);
            if (assessment is null
                || assessment.ClassId != filter.ClassId.Value
                || assessment.SubjectId != filter.SubjectId.Value)
            {
                TempData["Error"] = "Assessment does not match the selected class and subject.";
                return View(filter);
            }

            filter.AssessmentName = assessment.Name;
            filter.MaxMarks = assessment.MaxMarks;
            filter.PassingMarks = assessment.PassingMarks;
            filter.WorkflowStatus = assessment.MarksWorkflowStatus;
            filter.IsLocked = IsMarksLocked(assessment.MarksWorkflowStatus);
            filter.Loaded = true;

            var students = await _db.Students.AsNoTracking()
                .Where(s => s.ClassId == filter.ClassId.Value && s.Status == RecordStatus.Active)
                .OrderBy(s => s.RollNumber)
                .ToListAsync();

            var existing = await _db.Marks.AsNoTracking()
                .Where(m => m.AssessmentId == assessment.Id)
                .ToListAsync();
            var byStudent = existing.ToDictionary(m => m.StudentId);

            filter.Rows = new List<TeacherMarkRowViewModel>();
            foreach (var s in students)
            {
                byStudent.TryGetValue(s.Id, out var mark);
                var obtained = mark?.ObtainedMarks ?? 0;
                var absent = mark?.IsAbsent ?? false;
                var exempted = mark?.IsExempted ?? false;
                var pct = absent || exempted || mark?.IsNotApplicable == true
                    ? 0
                    : _grades.CalculatePercentage(obtained, assessment.MaxMarks);
                filter.Rows.Add(new TeacherMarkRowViewModel
                {
                    MarkId = mark?.Id,
                    StudentId = s.Id,
                    AdmissionNo = s.RollNumber,
                    RollNumber = s.RollNumber,
                    StudentName = s.FullName,
                    MaxMarks = assessment.MaxMarks,
                    ObtainedMarks = obtained,
                    IsAbsent = absent,
                    IsExempted = exempted,
                    Grade = mark?.Grade,
                    Percentage = pct,
                    Remarks = mark?.Remarks
                });
            }
        }

        return View(filter);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(TeacherMarksSaveViewModel model)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        var actor = ActorName(teacher);

        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, model.ClassId, model.SubjectId))
            return Forbid();

        var assessment = await _db.Assessments
            .FirstOrDefaultAsync(a => a.Id == model.AssessmentId);
        if (assessment is null
            || assessment.ClassId != model.ClassId
            || assessment.SubjectId != model.SubjectId)
        {
            TempData["Error"] = "Assessment does not match the selected class and subject.";
            return RedirectToAction(nameof(Entry), new
            {
                model.ClassId,
                model.SubjectId,
                AssessmentId = model.AssessmentId
            });
        }

        if (IsMarksLocked(assessment.MarksWorkflowStatus))
        {
            TempData["Error"] = $"Marks are {assessment.MarksWorkflowStatus} and cannot be edited.";
            return RedirectToAction(nameof(Entry), new
            {
                ClassId = model.ClassId,
                SubjectId = model.SubjectId,
                AssessmentId = model.AssessmentId,
                AcademicYear = assessment.AcademicYear,
                Term = assessment.Term
            });
        }

        var submit = string.Equals(model.Action, "Submit", StringComparison.OrdinalIgnoreCase);
        var targetStatus = submit ? ExamWorkflowStatuses.Submitted : ExamWorkflowStatuses.Draft;

        var studentIds = model.Rows.Select(r => r.StudentId).ToList();
        if (studentIds.Count != studentIds.Distinct().Count())
        {
            TempData["Error"] = "Duplicate students found in the marks list.";
            return RedirectToAction(nameof(Entry), new
            {
                ClassId = model.ClassId,
                SubjectId = model.SubjectId,
                AssessmentId = model.AssessmentId
            });
        }

        var activeStudentIds = await _db.Students.AsNoTracking()
            .Where(s => s.ClassId == model.ClassId && s.Status == RecordStatus.Active)
            .Select(s => s.Id)
            .ToListAsync();
        var activeSet = activeStudentIds.ToHashSet();

        var errors = new List<string>();
        foreach (var row in model.Rows)
        {
            if (!activeSet.Contains(row.StudentId))
            {
                errors.Add($"Student {row.StudentName} is not active in this class.");
                continue;
            }

            if (row.ObtainedMarks < 0)
                errors.Add($"{row.StudentName}: marks cannot be negative.");

            if (row.IsAbsent)
                row.ObtainedMarks = 0;

            if (!row.IsAbsent && !row.IsExempted && row.ObtainedMarks > assessment.MaxMarks)
                errors.Add($"{row.StudentName}: obtained marks cannot exceed {assessment.MaxMarks}.");
        }

        if (errors.Count > 0)
        {
            TempData["Error"] = string.Join(" ", errors.Take(5));
            return RedirectToAction(nameof(Entry), new
            {
                ClassId = model.ClassId,
                SubjectId = model.SubjectId,
                AssessmentId = model.AssessmentId,
                AcademicYear = assessment.AcademicYear,
                Term = assessment.Term
            });
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var existing = await _db.Marks
                .Where(m => m.AssessmentId == assessment.Id)
                .ToListAsync();
            var byStudent = existing.ToDictionary(m => m.StudentId);

            foreach (var row in model.Rows)
            {
                var obtained = row.IsAbsent || row.IsExempted ? 0 : row.ObtainedMarks;
                var percentage = row.IsAbsent || row.IsExempted
                    ? 0
                    : _grades.CalculatePercentage(obtained, assessment.MaxMarks);
                var grade = row.IsAbsent ? "Abs"
                    : row.IsExempted ? "Ex"
                    : await _grades.GetGradeAsync(percentage);

                if (byStudent.TryGetValue(row.StudentId, out var mark))
                {
                    mark.ObtainedMarks = obtained;
                    mark.Percentage = percentage;
                    mark.Grade = grade;
                    mark.IsAbsent = row.IsAbsent;
                    mark.IsExempted = row.IsExempted;
                    mark.Remarks = string.IsNullOrWhiteSpace(row.Remarks) ? null : row.Remarks.Trim();
                    mark.WorkflowStatus = targetStatus;
                    mark.ExamName = assessment.Name;
                    mark.ExamDate = assessment.AssessmentDate;
                    mark.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    _db.Marks.Add(new Mark
                    {
                        StudentId = row.StudentId,
                        ClassId = model.ClassId,
                        SubjectId = model.SubjectId,
                        AssessmentId = assessment.Id,
                        ObtainedMarks = obtained,
                        Percentage = percentage,
                        Grade = grade,
                        IsAbsent = row.IsAbsent,
                        IsExempted = row.IsExempted,
                        Remarks = string.IsNullOrWhiteSpace(row.Remarks) ? null : row.Remarks.Trim(),
                        WorkflowStatus = targetStatus,
                        ExamName = assessment.Name,
                        ExamDate = assessment.AssessmentDate,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            if (submit
                && assessment.MarksWorkflowStatus is ExamWorkflowStatuses.Draft
                    or ExamWorkflowStatuses.ChangesRequested
                    or ExamWorkflowStatuses.Submitted)
            {
                assessment.MarksWorkflowStatus = ExamWorkflowStatuses.Submitted;
                assessment.UpdatedAt = DateTime.UtcNow;
            }
            else if (!submit
                     && assessment.MarksWorkflowStatus is ExamWorkflowStatuses.Draft
                         or ExamWorkflowStatuses.ChangesRequested)
            {
                // keep draft / changes-requested
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            TempData["Error"] = "Failed to save marks. Please try again.";
            return RedirectToAction(nameof(Entry), new
            {
                ClassId = model.ClassId,
                SubjectId = model.SubjectId,
                AssessmentId = model.AssessmentId
            });
        }

        await _audit.LogAsync(teacher.Id, submit ? "MarksSubmitted" : "MarksDraftSaved",
            nameof(Assessment), assessment.Id,
            $"{model.Rows.Count} students — {assessment.Name}", actor);

        TempData["Success"] = submit
            ? "Marks submitted for review."
            : "Marks saved as draft.";
        return RedirectToAction(nameof(Entry), new
        {
            ClassId = model.ClassId,
            SubjectId = model.SubjectId,
            AssessmentId = model.AssessmentId,
            AcademicYear = assessment.AcademicYear,
            Term = assessment.Term,
            AssessmentTypeId = assessment.AssessmentTypeId
        });
    }

    [HttpGet]
    public async Task<IActionResult> ExportTemplate(int assessmentId, int classId, int subjectId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, classId, subjectId))
            return Forbid();

        var assessment = await _db.Assessments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assessmentId && a.ClassId == classId && a.SubjectId == subjectId);
        if (assessment is null) return NotFound();

        var students = await _db.Students.AsNoTracking()
            .Where(s => s.ClassId == classId && s.Status == RecordStatus.Active)
            .OrderBy(s => s.RollNumber)
            .ToListAsync();

        var existing = await _db.Marks.AsNoTracking()
            .Where(m => m.AssessmentId == assessmentId)
            .ToDictionaryAsync(m => m.StudentId);

        var sb = new StringBuilder();
        sb.AppendLine("RollNumber,StudentName,ObtainedMarks,Absent,Exempted,Remarks");
        foreach (var s in students)
        {
            existing.TryGetValue(s.Id, out var mark);
            var obtained = mark?.ObtainedMarks ?? 0;
            var absent = mark?.IsAbsent == true ? "Y" : "N";
            var exempted = mark?.IsExempted == true ? "Y" : "N";
            var remarks = (mark?.Remarks ?? string.Empty).Replace("\"", "\"\"");
            sb.AppendLine($"{Escape(s.RollNumber)},{Escape(s.FullName)},{obtained.ToString(CultureInfo.InvariantCulture)},{absent},{exempted},{Escape(remarks)}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"marks-template-{assessment.Name.Replace(' ', '-')}.csv";
        return File(bytes, "text/csv", fileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(int assessmentId, int classId, int subjectId, IFormFile? file)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        if (!await TeacherAuthorization.IsAssignedAsync(_db, teacher.Id, classId, subjectId))
            return Forbid();

        var assessment = await _db.Assessments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assessmentId && a.ClassId == classId && a.SubjectId == subjectId);
        if (assessment is null) return NotFound();
        if (IsMarksLocked(assessment.MarksWorkflowStatus))
        {
            TempData["Error"] = "Cannot import into locked/approved/published assessments.";
            return RedirectToAction(nameof(Entry), new { AssessmentId = assessmentId, ClassId = classId, SubjectId = subjectId });
        }

        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please choose a CSV file.";
            return RedirectToAction(nameof(Entry), new { AssessmentId = assessmentId, ClassId = classId, SubjectId = subjectId });
        }

        var students = await _db.Students.AsNoTracking()
            .Where(s => s.ClassId == classId && s.Status == RecordStatus.Active)
            .ToListAsync();
        var byRoll = students.ToDictionary(s => s.RollNumber, StringComparer.OrdinalIgnoreCase);

        var ok = 0;
        var errors = new List<string>();
        var rows = new List<TeacherMarkRowViewModel>();

        using var reader = new StreamReader(file.OpenReadStream());
        var header = await reader.ReadLineAsync();
        if (header is null || !header.Contains("RollNumber", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Invalid CSV. Expected header: RollNumber,StudentName,ObtainedMarks,Absent,Exempted,Remarks";
            return RedirectToAction(nameof(Entry), new { AssessmentId = assessmentId, ClassId = classId, SubjectId = subjectId });
        }

        var lineNo = 1;
        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line is null) break;
            lineNo++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = ParseCsvLine(line);
            if (parts.Count < 3)
            {
                errors.Add($"Line {lineNo}: not enough columns.");
                continue;
            }

            var roll = parts[0].Trim();
            if (!byRoll.TryGetValue(roll, out var student))
            {
                errors.Add($"Line {lineNo}: unknown roll '{roll}'.");
                continue;
            }

            if (!decimal.TryParse(parts[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var obtained))
            {
                errors.Add($"Line {lineNo}: invalid marks for {roll}.");
                continue;
            }

            var absent = parts.Count > 3 && IsYes(parts[3]);
            var exempted = parts.Count > 4 && IsYes(parts[4]);
            var remarks = parts.Count > 5 ? parts[5] : null;
            if (absent) obtained = 0;
            if (!absent && !exempted && obtained > assessment.MaxMarks)
            {
                errors.Add($"Line {lineNo}: {roll} exceeds max marks.");
                continue;
            }

            if (obtained < 0)
            {
                errors.Add($"Line {lineNo}: {roll} has negative marks.");
                continue;
            }

            rows.Add(new TeacherMarkRowViewModel
            {
                StudentId = student.Id,
                RollNumber = student.RollNumber,
                AdmissionNo = student.RollNumber,
                StudentName = student.FullName,
                MaxMarks = assessment.MaxMarks,
                ObtainedMarks = obtained,
                IsAbsent = absent,
                IsExempted = exempted,
                Remarks = remarks
            });
            ok++;
        }

        var saved = 0;
        if (rows.Count > 0)
        {
            var trackedAssessment = await _db.Assessments.FirstAsync(a => a.Id == assessmentId);
            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var existing = await _db.Marks.Where(m => m.AssessmentId == assessmentId).ToListAsync();
                var byStudent = existing.ToDictionary(m => m.StudentId);
                foreach (var row in rows)
                {
                    var obtained = row.IsAbsent || row.IsExempted ? 0 : row.ObtainedMarks;
                    var percentage = row.IsAbsent || row.IsExempted
                        ? 0
                        : _grades.CalculatePercentage(obtained, trackedAssessment.MaxMarks);
                    var grade = row.IsAbsent ? "Abs"
                        : row.IsExempted ? "Ex"
                        : await _grades.GetGradeAsync(percentage);

                    if (byStudent.TryGetValue(row.StudentId, out var mark))
                    {
                        mark.ObtainedMarks = obtained;
                        mark.Percentage = percentage;
                        mark.Grade = grade;
                        mark.IsAbsent = row.IsAbsent;
                        mark.IsExempted = row.IsExempted;
                        mark.Remarks = string.IsNullOrWhiteSpace(row.Remarks) ? null : row.Remarks.Trim();
                        mark.WorkflowStatus = ExamWorkflowStatuses.Draft;
                        mark.ExamName = trackedAssessment.Name;
                        mark.ExamDate = trackedAssessment.AssessmentDate;
                        mark.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        _db.Marks.Add(new Mark
                        {
                            StudentId = row.StudentId,
                            ClassId = classId,
                            SubjectId = subjectId,
                            AssessmentId = assessmentId,
                            ObtainedMarks = obtained,
                            Percentage = percentage,
                            Grade = grade,
                            IsAbsent = row.IsAbsent,
                            IsExempted = row.IsExempted,
                            Remarks = string.IsNullOrWhiteSpace(row.Remarks) ? null : row.Remarks.Trim(),
                            WorkflowStatus = ExamWorkflowStatuses.Draft,
                            ExamName = trackedAssessment.Name,
                            ExamDate = trackedAssessment.AssessmentDate,
                            CreatedAt = DateTime.UtcNow
                        });
                    }

                    saved++;
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                await _audit.LogAsync(teacher.Id, "MarksImported", nameof(Assessment), assessmentId,
                    $"{saved} rows imported as draft", ActorName(teacher));
            }
            catch
            {
                await tx.RollbackAsync();
                TempData["Error"] = "Valid rows were parsed but saving failed. Please try again.";
                return RedirectToAction(nameof(Entry), new { AssessmentId = assessmentId, ClassId = classId, SubjectId = subjectId });
            }
        }

        ViewBag.AssessmentId = assessmentId;
        ViewBag.ClassId = classId;
        ViewBag.SubjectId = subjectId;
        ViewBag.OkCount = ok;
        ViewBag.SavedCount = saved;
        ViewBag.ErrorCount = errors.Count;
        ViewBag.Errors = errors.Take(20).ToList();
        ViewBag.Rows = rows;
        TempData["Success"] = $"Import complete: {saved} row(s) saved as draft. {errors.Count} row(s) failed validation.";
        return View("ImportResult");
    }

    private static bool IsMarksLocked(string? status) =>
        status is ExamWorkflowStatuses.Locked
            or ExamWorkflowStatuses.Published
            or ExamWorkflowStatuses.Approved;

    private static bool IsYes(string? value) =>
        string.Equals(value?.Trim(), "Y", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value?.Trim(), "Yes", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value?.Trim(), "True", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value?.Trim(), "1", StringComparison.OrdinalIgnoreCase);

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else inQuotes = false;
                }
                else sb.Append(c);
            }
            else
            {
                if (c == '"') inQuotes = true;
                else if (c == ',')
                {
                    result.Add(sb.ToString());
                    sb.Clear();
                }
                else sb.Append(c);
            }
        }
        result.Add(sb.ToString());
        return result;
    }

    private string ActorName(Teacher teacher) =>
        teacher.UserName ?? User.Identity?.Name ?? string.Empty;

    private async Task<Teacher?> RequireTeacherAsync() =>
        await _teacherContext.GetCurrentTeacherAsync(User);

    private async Task FillFilterAsync(int teacherId, TeacherMarksEntryFilterViewModel filter)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        filter.AcademicYears = assignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y)
            .Select(y => new SelectListItem(y, y, y == filter.AcademicYear)).ToList();
        if (filter.AcademicYears.Count == 0)
        {
            var y = TeacherPortalDefaults.CurrentAcademicYear();
            filter.AcademicYears.Add(new SelectListItem(y, y, true));
            filter.AcademicYear ??= y;
        }

        filter.Classes = assignments.GroupBy(a => a.ClassId).Select(g => g.First())
            .Select(a => new SelectListItem(TeacherAuthorization.FormatClass(a.Class), a.ClassId.ToString(), a.ClassId == filter.ClassId)).ToList();

        var subjectQuery = assignments.AsEnumerable();
        if (filter.ClassId.HasValue)
            subjectQuery = subjectQuery.Where(a => a.ClassId == filter.ClassId.Value);
        filter.Subjects = subjectQuery.GroupBy(a => a.SubjectId).Select(g => g.First())
            .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), a.SubjectId == filter.SubjectId)).ToList();

        filter.AssessmentTypes = await _db.AssessmentTypes.AsNoTracking()
            .Where(t => t.Status == RecordStatus.Active)
            .OrderBy(t => t.DisplayOrder)
            .Select(t => new SelectListItem(t.Name, t.Id.ToString(), t.Id == filter.AssessmentTypeId))
            .ToListAsync();

        filter.Assessments = new List<SelectListItem>();
        if (filter.ClassId.HasValue && filter.SubjectId.HasValue)
        {
            var aq = _db.Assessments.AsNoTracking()
                .Where(a => a.ClassId == filter.ClassId.Value
                            && a.SubjectId == filter.SubjectId.Value
                            && a.Status == RecordStatus.Active);
            if (!string.IsNullOrWhiteSpace(filter.AcademicYear))
                aq = aq.Where(a => a.AcademicYear == filter.AcademicYear);
            if (!string.IsNullOrWhiteSpace(filter.Term))
                aq = aq.Where(a => a.Term == filter.Term);
            if (filter.AssessmentTypeId.HasValue)
                aq = aq.Where(a => a.AssessmentTypeId == filter.AssessmentTypeId.Value);

            filter.Assessments = await aq.OrderByDescending(a => a.AssessmentDate)
                .Select(a => new SelectListItem(
                    a.Name + " (" + a.MaxMarks + ") — " + a.MarksWorkflowStatus,
                    a.Id.ToString(),
                    a.Id == filter.AssessmentId))
                .ToListAsync();
        }
    }
}

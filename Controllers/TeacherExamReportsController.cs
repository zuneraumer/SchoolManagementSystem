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
public class TeacherExamReportsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITeacherContextService _teacherContext;
    private readonly IResultCalculationService _results;
    private readonly IGradeService _grades;

    public TeacherExamReportsController(
        ApplicationDbContext context,
        ITeacherContextService teacherContext,
        IResultCalculationService results,
        IGradeService grades)
    {
        _context = context;
        _teacherContext = teacherContext;
        _results = results;
        _grades = grades;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> StudentResult(TeacherReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillFilterAsync(teacher.Id, filter);

        if (!filter.StudentId.HasValue)
            return View((StudentResultSummary?)null);

        var student = await _context.Students.AsNoTracking()
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == filter.StudentId.Value);
        if (student is null) return NotFound();

        var assignedClassIds = await AssignedClassIdsAsync(teacher.Id);
        if (!assignedClassIds.Contains(student.ClassId))
            return Forbid();

        var subjectIds = await AssignedSubjectIdsForClassAsync(teacher.Id, student.ClassId);
        var marks = await _context.Marks
            .Include(m => m.Subject)
            .Include(m => m.Assessment)
            .Where(m => m.StudentId == student.Id && subjectIds.Contains(m.SubjectId))
            .AsNoTracking()
            .ToListAsync();

        var assessmentIds = marks.Select(m => m.AssessmentId).Distinct().ToList();
        var assessments = await _context.Assessments
            .Include(a => a.Subject)
            .Where(a => assessmentIds.Contains(a.Id))
            .AsNoTracking()
            .ToListAsync();

        var summary = await _results.BuildStudentSummaryAsync(student, marks, assessments);
        return View(summary);
    }

    [HttpGet]
    public async Task<IActionResult> ClassResult(TeacherReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillFilterAsync(teacher.Id, filter);

        if (!filter.ClassId.HasValue)
            return View(Enumerable.Empty<StudentResultSummary>());

        var assignedClassIds = await AssignedClassIdsAsync(teacher.Id);
        if (!assignedClassIds.Contains(filter.ClassId.Value))
            return Forbid();

        var summaries = await BuildClassSummariesAsync(teacher.Id, filter.ClassId.Value);
        var ranked = _results.AssignPositions(summaries);

        if (string.Equals(filter.Export, "csv", StringComparison.OrdinalIgnoreCase))
            return CsvClassResult(ranked, filter.ClassId.Value);

        return View(ranked);
    }

    [HttpGet]
    public async Task<IActionResult> SubjectResult(TeacherReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillFilterAsync(teacher.Id, filter);

        if (!filter.ClassId.HasValue || !filter.SubjectId.HasValue)
        {
            ViewBag.Stats = null;
            return View(Enumerable.Empty<SubjectReportRow>());
        }

        if (!await TeacherAuthorization.IsAssignedAsync(_context, teacher.Id, filter.ClassId.Value, filter.SubjectId.Value))
            return Forbid();

        var marks = await _context.Marks
            .Include(m => m.Student)
            .Include(m => m.Assessment)
            .Where(m => m.ClassId == filter.ClassId.Value
                        && m.SubjectId == filter.SubjectId.Value
                        && m.Assessment != null
                        && ExamWorkflowStatuses.IsVisibleToStudents(m.Assessment.MarksWorkflowStatus))
            .AsNoTracking()
            .ToListAsync();

        var rows = new List<SubjectReportRow>();
        foreach (var group in marks.GroupBy(m => m.StudentId).OrderBy(g => g.First().Student!.RollNumber))
        {
            var student = group.First().Student!;
            var max = group.Sum(m => m.IsExempted || m.IsNotApplicable ? 0 : m.Assessment!.MaxMarks);
            var obtained = group.Where(m => !m.IsAbsent && !m.IsExempted && !m.IsNotApplicable)
                .Sum(m => m.ObtainedMarks);
            var pct = _grades.CalculatePercentage(obtained, max);
            var rule = await _grades.GetRuleAsync(pct);
            rows.Add(new SubjectReportRow
            {
                RollNumber = student.RollNumber,
                StudentName = student.FullName,
                MaxMarks = max,
                ObtainedMarks = obtained,
                Percentage = pct,
                Grade = await _grades.GetGradeAsync(pct),
                PassFail = rule?.ResultStatus ?? (pct >= 50 ? "Pass" : "Fail")
            });
        }

        ViewBag.Stats = rows.Count == 0
            ? null
            : new
            {
                Highest = rows.Max(r => r.ObtainedMarks),
                Lowest = rows.Min(r => r.ObtainedMarks),
                Average = Math.Round(rows.Average(r => r.ObtainedMarks), 2),
                PassPercentage = Math.Round(rows.Count(r => r.PassFail == "Pass") * 100m / rows.Count, 2),
                FailPercentage = Math.Round(rows.Count(r => r.PassFail == "Fail") * 100m / rows.Count, 2)
            };

        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Overall(TeacherReportFilterViewModel filter)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();
        await FillFilterAsync(teacher.Id, filter);

        var assignedClassIds = await AssignedClassIdsAsync(teacher.Id);
        var classIds = filter.ClassId.HasValue
            ? assignedClassIds.Where(id => id == filter.ClassId.Value).ToList()
            : assignedClassIds;

        var allSummaries = new List<StudentResultSummary>();
        foreach (var id in classIds)
            allSummaries.AddRange(await BuildClassSummariesAsync(teacher.Id, id));

        var ranked = _results.AssignPositions(allSummaries);
        var appeared = ranked.Where(s => s.TotalMaxMarks > 0).ToList();
        var passed = appeared.Count(s => s.PassFail == "Pass");
        var failed = appeared.Count(s => s.PassFail == "Fail");

        var gradeGroups = appeared
            .GroupBy(s => s.OverallGrade)
            .Select(g => new { Grade = g.Key, Count = g.Count() })
            .OrderBy(g => g.Grade)
            .ToList();

        ViewBag.Summary = new
        {
            TotalStudents = ranked.Count,
            Appeared = appeared.Count,
            Passed = passed,
            Failed = failed,
            PassPercentage = appeared.Count == 0 ? 0 : Math.Round(passed * 100m / appeared.Count, 2),
            FailPercentage = appeared.Count == 0 ? 0 : Math.Round(failed * 100m / appeared.Count, 2),
            Highest = appeared.Count == 0 ? 0 : appeared.Max(s => s.OverallPercentage),
            Lowest = appeared.Count == 0 ? 0 : appeared.Min(s => s.OverallPercentage),
            Average = appeared.Count == 0 ? 0 : Math.Round(appeared.Average(s => s.OverallPercentage), 2),
            GradeDistribution = gradeGroups,
            TopStudents = ranked.Where(s => s.PassFail == "Pass").Take(10).ToList(),
            NeedsImprovement = ranked.Where(s => s.PassFail == "Fail" || s.OverallPercentage < 60).Take(10).ToList()
        };

        return View(ranked);
    }

    [HttpGet]
    public async Task<IActionResult> ResultCard(int studentId, int classId)
    {
        var teacher = await RequireTeacherAsync();
        if (teacher is null) return Forbid();

        var assignedClassIds = await AssignedClassIdsAsync(teacher.Id);
        if (!assignedClassIds.Contains(classId))
            return Forbid();

        var student = await _context.Students.AsNoTracking()
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.ClassId == classId);
        if (student is null) return NotFound();

        var subjectIds = await AssignedSubjectIdsForClassAsync(teacher.Id, classId);
        var marks = await _context.Marks
            .Include(m => m.Subject)
            .Include(m => m.Assessment)
            .Where(m => m.StudentId == student.Id && subjectIds.Contains(m.SubjectId))
            .AsNoTracking()
            .ToListAsync();

        var assessmentIds = marks.Select(m => m.AssessmentId).Distinct().ToList();
        var assessments = await _context.Assessments
            .Include(a => a.Subject)
            .Where(a => assessmentIds.Contains(a.Id))
            .AsNoTracking()
            .ToListAsync();

        var summary = await _results.BuildStudentSummaryAsync(student, marks, assessments);
        return View(summary);
    }

    public sealed class SubjectReportRow
    {
        public string RollNumber { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public decimal MaxMarks { get; set; }
        public decimal ObtainedMarks { get; set; }
        public decimal Percentage { get; set; }
        public string Grade { get; set; } = "F";
        public string PassFail { get; set; } = "Fail";
    }

    private IActionResult CsvClassResult(IEnumerable<StudentResultSummary> ranked, int classId)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Position,RollNumber,StudentName,MaxMarks,ObtainedMarks,Percentage,Grade,Result,FailedSubjects");
        foreach (var s in ranked)
        {
            sb.Append(s.Position).Append(',')
                .Append(Escape(s.RollNumber)).Append(',')
                .Append(Escape(s.StudentName)).Append(',')
                .Append(s.TotalMaxMarks.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(s.TotalObtainedMarks.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(s.OverallPercentage.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Escape(s.OverallGrade)).Append(',')
                .Append(Escape(s.PassFail)).Append(',')
                .Append(s.FailedSubjects)
                .AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", $"class-result-{classId}.csv");
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private async Task<List<StudentResultSummary>> BuildClassSummariesAsync(int teacherId, int classId)
    {
        var subjectIds = await AssignedSubjectIdsForClassAsync(teacherId, classId);
        var students = await _context.Students
            .Include(s => s.Class)
            .Where(s => s.ClassId == classId && s.Status == RecordStatus.Active)
            .AsNoTracking()
            .ToListAsync();

        var marks = await _context.Marks
            .Include(m => m.Subject)
            .Include(m => m.Assessment)
            .Where(m => m.ClassId == classId && subjectIds.Contains(m.SubjectId))
            .AsNoTracking()
            .ToListAsync();

        var assessments = await _context.Assessments
            .Include(a => a.Subject)
            .Where(a => a.ClassId == classId && subjectIds.Contains(a.SubjectId))
            .AsNoTracking()
            .ToListAsync();

        var list = new List<StudentResultSummary>();
        foreach (var student in students)
        {
            var studentMarks = marks.Where(m => m.StudentId == student.Id).ToList();
            list.Add(await _results.BuildStudentSummaryAsync(student, studentMarks, assessments));
        }

        return list;
    }

    private async Task<List<int>> AssignedClassIdsAsync(int teacherId)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        return assignments.Select(a => a.ClassId).Distinct().ToList();
    }

    private async Task<HashSet<int>> AssignedSubjectIdsForClassAsync(int teacherId, int classId)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        return assignments.Where(a => a.ClassId == classId).Select(a => a.SubjectId).ToHashSet();
    }

    private async Task FillFilterAsync(int teacherId, TeacherReportFilterViewModel filter)
    {
        var assignments = await _teacherContext.GetActiveAssignmentsAsync(teacherId);
        filter.AcademicYears = assignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y)
            .Select(y => new SelectListItem(y, y, y == filter.AcademicYear)).ToList();

        filter.Classes = assignments.GroupBy(a => a.ClassId).Select(g => g.First())
            .Select(a => new SelectListItem(TeacherAuthorization.FormatClass(a.Class), a.ClassId.ToString(), a.ClassId == filter.ClassId)).ToList();

        var subjectQuery = assignments.AsEnumerable();
        if (filter.ClassId.HasValue)
            subjectQuery = subjectQuery.Where(a => a.ClassId == filter.ClassId.Value);
        filter.Subjects = subjectQuery.GroupBy(a => a.SubjectId).Select(g => g.First())
            .Select(a => new SelectListItem(a.Subject!.Name, a.SubjectId.ToString(), a.SubjectId == filter.SubjectId)).ToList();

        filter.Students = new List<SelectListItem>();
        if (filter.ClassId.HasValue)
        {
            filter.Students = await _context.Students.AsNoTracking()
                .Where(s => s.ClassId == filter.ClassId.Value && s.Status == RecordStatus.Active)
                .OrderBy(s => s.RollNumber)
                .Select(s => new SelectListItem(
                    s.RollNumber + " - " + s.FirstName + " " + s.LastName,
                    s.Id.ToString(),
                    s.Id == filter.StudentId))
                .ToListAsync();
        }

        ViewBag.Filter = filter;
        ViewBag.Classes = new SelectList(filter.Classes, "Value", "Text", filter.ClassId?.ToString());
        ViewBag.Subjects = new SelectList(filter.Subjects, "Value", "Text", filter.SubjectId?.ToString());
        ViewBag.Students = new SelectList(filter.Students, "Value", "Text", filter.StudentId?.ToString());
    }

    private async Task<Teacher?> RequireTeacherAsync() =>
        await _teacherContext.GetCurrentTeacherAsync(User);
}

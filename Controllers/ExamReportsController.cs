using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class ExamReportsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IResultCalculationService _results;
    private readonly IGradeService _grades;

    public ExamReportsController(
        ApplicationDbContext context,
        IResultCalculationService results,
        IGradeService grades)
    {
        _context = context;
        _results = results;
        _grades = grades;
    }

    public async Task<IActionResult> Index()
    {
        await PopulateFiltersAsync();
        return View();
    }

    public async Task<IActionResult> StudentWise(int? studentId, int? classId)
    {
        await PopulateFiltersAsync(classId, studentId: studentId);
        if (!studentId.HasValue)
        {
            return View((StudentResultSummary?)null);
        }

        var student = await _context.Students
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == studentId.Value);
        if (student is null)
        {
            return NotFound();
        }

        var marks = await _context.Marks
            .Include(m => m.Subject)
            .Include(m => m.Assessment)
            .Where(m => m.StudentId == student.Id)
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

    public async Task<IActionResult> ClassWise(int? classId)
    {
        await PopulateFiltersAsync(classId);
        if (!classId.HasValue)
        {
            return View(Enumerable.Empty<StudentResultSummary>());
        }

        var summaries = await BuildClassSummariesAsync(classId.Value);
        return View(_results.AssignPositions(summaries));
    }

    public async Task<IActionResult> SubjectWise(int? classId, int? subjectId)
    {
        await PopulateFiltersAsync(classId, subjectId);
        if (!classId.HasValue || !subjectId.HasValue)
        {
            ViewBag.Stats = null;
            return View(Enumerable.Empty<SubjectReportRow>());
        }

        var marks = await _context.Marks
            .Include(m => m.Student)
            .Include(m => m.Assessment)
            .Where(m => m.ClassId == classId.Value
                        && m.SubjectId == subjectId.Value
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
            rows.Add(new SubjectReportRow
            {
                RollNumber = student.RollNumber,
                StudentName = student.FullName,
                MaxMarks = max,
                ObtainedMarks = obtained,
                Percentage = pct,
                Grade = await _grades.GetGradeAsync(pct),
                PassFail = pct >= 50 ? "Pass" : "Fail"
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

    public async Task<IActionResult> Overall(int? classId)
    {
        await PopulateFiltersAsync(classId);
        var classIds = classId.HasValue
            ? new List<int> { classId.Value }
            : await _context.Classes.Select(c => c.Id).ToListAsync();

        var allSummaries = new List<StudentResultSummary>();
        foreach (var id in classIds)
        {
            allSummaries.AddRange(await BuildClassSummariesAsync(id));
        }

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

    private async Task<List<StudentResultSummary>> BuildClassSummariesAsync(int classId)
    {
        var students = await _context.Students
            .Include(s => s.Class)
            .Where(s => s.ClassId == classId && s.Status == RecordStatus.Active)
            .AsNoTracking()
            .ToListAsync();

        var marks = await _context.Marks
            .Include(m => m.Subject)
            .Include(m => m.Assessment)
            .Where(m => m.ClassId == classId)
            .AsNoTracking()
            .ToListAsync();

        var assessments = await _context.Assessments
            .Include(a => a.Subject)
            .Where(a => a.ClassId == classId)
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

    private async Task PopulateFiltersAsync(int? classId = null, int? subjectId = null, int? studentId = null)
    {
        ViewBag.Classes = new SelectList(
            await _context.Classes.OrderBy(c => c.Name).ToListAsync(), "Id", "Name", classId);

        var subjects = classId.HasValue
            ? await _context.ClassSubjects.Where(cs => cs.ClassId == classId.Value)
                .Select(cs => cs.Subject!).OrderBy(s => s.Name).ToListAsync()
            : await _context.Subjects.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Subjects = new SelectList(subjects, "Id", "Name", subjectId);

        var students = classId.HasValue
            ? await _context.Students.Where(s => s.ClassId == classId.Value)
                .OrderBy(s => s.RollNumber).ToListAsync()
            : await _context.Students.OrderBy(s => s.RollNumber).Take(200).ToListAsync();
        ViewBag.Students = new SelectList(
            students.Select(s => new { s.Id, Name = $"{s.RollNumber} - {s.FullName}" }),
            "Id", "Name", studentId);
    }
}

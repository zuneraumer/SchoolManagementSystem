using SchoolManagment.Models;

namespace SchoolManagment.Services.Exam;

public sealed class SubjectResultLine
{
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public decimal MaxMarks { get; set; }
    public decimal ObtainedMarks { get; set; }
    public decimal WeightageTotal { get; set; }
    public decimal WeightedScore { get; set; }
    public decimal Percentage { get; set; }
    public string Grade { get; set; } = "F";
    public string ResultStatus { get; set; } = "Fail";
}

public sealed class StudentResultSummary
{
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public decimal TotalMaxMarks { get; set; }
    public decimal TotalObtainedMarks { get; set; }
    public decimal OverallPercentage { get; set; }
    public string OverallGrade { get; set; } = "F";
    public string PassFail { get; set; } = "Fail";
    public int Position { get; set; }
    public int FailedSubjects { get; set; }
    public List<SubjectResultLine> Subjects { get; set; } = new();
}

public interface IResultCalculationService
{
    Task<StudentResultSummary> BuildStudentSummaryAsync(
        Student student,
        IReadOnlyList<Mark> marks,
        IReadOnlyList<Assessment> assessments,
        CancellationToken cancellationToken = default);

    List<StudentResultSummary> AssignPositions(
        IEnumerable<StudentResultSummary> summaries,
        bool skipAfterTie = true,
        bool excludeFails = false);
}

public class ResultCalculationService : IResultCalculationService
{
    private readonly IGradeService _gradeService;

    public ResultCalculationService(IGradeService gradeService)
    {
        _gradeService = gradeService;
    }

    public async Task<StudentResultSummary> BuildStudentSummaryAsync(
        Student student,
        IReadOnlyList<Mark> marks,
        IReadOnlyList<Assessment> assessments,
        CancellationToken cancellationToken = default)
    {
        var assessmentMap = assessments.ToDictionary(a => a.Id);
        var includedMarks = marks
            .Where(m => !m.IsExempted && !m.IsNotApplicable)
            .Where(m => assessmentMap.TryGetValue(m.AssessmentId, out var a)
                        && a.IncludedInFinalResult
                        && ExamWorkflowStatuses.IsVisibleToStudents(a.MarksWorkflowStatus))
            .ToList();

        var bySubject = includedMarks.GroupBy(m => m.SubjectId);
        var lines = new List<SubjectResultLine>();

        foreach (var group in bySubject)
        {
            decimal max = 0, obtained = 0, weightSum = 0, weighted = 0;
            string subjectName = group.First().Subject?.Name
                ?? assessments.FirstOrDefault(a => a.SubjectId == group.Key)?.Subject?.Name
                ?? "-";

            foreach (var mark in group)
            {
                if (!assessmentMap.TryGetValue(mark.AssessmentId, out var assessment))
                {
                    continue;
                }

                if (mark.IsAbsent)
                {
                    max += assessment.MaxMarks;
                    continue;
                }

                max += assessment.MaxMarks;
                obtained += mark.ObtainedMarks;
                if (assessment.Weightage > 0)
                {
                    weightSum += assessment.Weightage;
                    weighted += _gradeService.CalculateWeightedScore(
                        mark.ObtainedMarks, assessment.MaxMarks, assessment.Weightage);
                }
            }

            var percentage = weightSum > 0
                ? Math.Round(weighted / weightSum * 100m, 2)
                : _gradeService.CalculatePercentage(obtained, max);
            var grade = await _gradeService.GetGradeAsync(percentage, cancellationToken);
            var rule = await _gradeService.GetRuleAsync(percentage, cancellationToken);

            lines.Add(new SubjectResultLine
            {
                SubjectId = group.Key,
                SubjectName = subjectName,
                MaxMarks = max,
                ObtainedMarks = obtained,
                WeightageTotal = weightSum,
                WeightedScore = weighted,
                Percentage = percentage,
                Grade = grade,
                ResultStatus = rule?.ResultStatus
                    ?? (percentage >= 50 ? "Pass" : "Fail")
            });
        }

        var totalMax = lines.Sum(l => l.MaxMarks);
        var totalObtained = lines.Sum(l => l.ObtainedMarks);
        var overallPct = _gradeService.CalculatePercentage(totalObtained, totalMax);
        var overallGrade = await _gradeService.GetGradeAsync(overallPct, cancellationToken);
        var overallRule = await _gradeService.GetRuleAsync(overallPct, cancellationToken);
        var failed = lines.Count(l => !string.Equals(l.ResultStatus, "Pass", StringComparison.OrdinalIgnoreCase));

        return new StudentResultSummary
        {
            StudentId = student.Id,
            StudentName = student.FullName,
            RollNumber = student.RollNumber,
            ClassName = student.Class is null
                ? "-"
                : string.IsNullOrEmpty(student.Class.Section)
                    ? student.Class.Name
                    : $"{student.Class.Name} - {student.Class.Section}",
            TotalMaxMarks = totalMax,
            TotalObtainedMarks = totalObtained,
            OverallPercentage = overallPct,
            OverallGrade = overallGrade,
            PassFail = failed == 0 && lines.Count > 0
                ? (overallRule?.ResultStatus ?? "Pass")
                : "Fail",
            FailedSubjects = failed,
            Subjects = lines.OrderBy(l => l.SubjectName).ToList()
        };
    }

    public List<StudentResultSummary> AssignPositions(
        IEnumerable<StudentResultSummary> summaries,
        bool skipAfterTie = true,
        bool excludeFails = false)
    {
        var list = summaries
            .Where(s => !excludeFails || s.PassFail == "Pass")
            .OrderByDescending(s => s.OverallPercentage)
            .ThenByDescending(s => s.TotalObtainedMarks)
            .ThenBy(s => s.RollNumber)
            .ToList();

        int position = 1;
        for (var i = 0; i < list.Count; i++)
        {
            if (i > 0
                && list[i].OverallPercentage == list[i - 1].OverallPercentage
                && list[i].TotalObtainedMarks == list[i - 1].TotalObtainedMarks)
            {
                list[i].Position = list[i - 1].Position;
            }
            else
            {
                list[i].Position = skipAfterTie ? i + 1 : position;
                position++;
            }
        }

        return list;
    }
}

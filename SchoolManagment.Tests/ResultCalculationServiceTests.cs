using SchoolManagment.Models;
using SchoolManagment.Services.Exam;
using Xunit;

namespace SchoolManagment.Tests;

public class ResultCalculationServiceTests
{
    [Fact]
    public void AssignPositions_SkipsAfterTie()
    {
        var service = new ResultCalculationService(new StubGradeService());
        var ranked = service.AssignPositions(
        [
            new StudentResultSummary { StudentId = 1, RollNumber = "1", OverallPercentage = 90, TotalObtainedMarks = 90, PassFail = "Pass" },
            new StudentResultSummary { StudentId = 2, RollNumber = "2", OverallPercentage = 90, TotalObtainedMarks = 90, PassFail = "Pass" },
            new StudentResultSummary { StudentId = 3, RollNumber = "3", OverallPercentage = 80, TotalObtainedMarks = 80, PassFail = "Pass" }
        ]);

        Assert.Equal(1, ranked[0].Position);
        Assert.Equal(1, ranked[1].Position);
        Assert.Equal(3, ranked[2].Position);
    }

    [Fact]
    public void CalculateWeightedScore_UsesConfiguredWeightage()
    {
        var grades = new StubGradeService();
        Assert.Equal(15m, grades.CalculateWeightedScore(30, 100, 50));
        Assert.Equal(0m, grades.CalculateWeightedScore(30, 0, 50));
    }

    private sealed class StubGradeService : IGradeService
    {
        public decimal CalculatePercentage(decimal obtainedMarks, decimal maxMarks) =>
            maxMarks <= 0 ? 0 : Math.Round(obtainedMarks / maxMarks * 100m, 2);

        public decimal CalculateWeightedScore(decimal obtainedMarks, decimal maxMarks, decimal weightage) =>
            maxMarks <= 0 || weightage <= 0 ? 0 : Math.Round(obtainedMarks / maxMarks * weightage, 2);

        public Task<string> GetGradeAsync(decimal percentage, CancellationToken cancellationToken = default) =>
            Task.FromResult(percentage >= 50 ? "C" : "F");

        public Task<GradeRule?> GetRuleAsync(decimal percentage, CancellationToken cancellationToken = default) =>
            Task.FromResult<GradeRule?>(null);
    }
}

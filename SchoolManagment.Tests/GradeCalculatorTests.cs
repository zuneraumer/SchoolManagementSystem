using Xunit;
using SchoolManagment.Services;

namespace SchoolManagment.Tests;

public class GradeCalculatorTests
{
    [Theory]
    [InlineData(90, 100, 90)]
    [InlineData(45, 50, 90)]
    [InlineData(0, 100, 0)]
    [InlineData(10, 0, 0)]
    public void CalculatePercentage_ReturnsExpected(decimal obtained, decimal max, decimal expected)
    {
        Assert.Equal(expected, GradeCalculator.CalculatePercentage(obtained, max));
    }

    [Theory]
    [InlineData(95, "A+")]
    [InlineData(85, "A")]
    [InlineData(75, "B")]
    [InlineData(65, "C")]
    [InlineData(55, "D")]
    [InlineData(40, "F")]
    public void CalculateGrade_ReturnsExpected(decimal percentage, string expected)
    {
        Assert.Equal(expected, GradeCalculator.CalculateGrade(percentage));
    }
}

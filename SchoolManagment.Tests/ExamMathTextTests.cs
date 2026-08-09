using Xunit;
using SchoolManagment.Services.Exam;

namespace SchoolManagment.Tests;

public class ExamMathTextTests
{
    [Theory]
    [InlineData("What is the value of \\(7^2\\)?", "What is the value of 7<sup>2</sup>?")]
    [InlineData("What is the value of 7^2?", "What is the value of 7<sup>2</sup>?")]
    [InlineData("Area is $x^{2}$", "Area is x<sup>2</sup>")]
    [InlineData("H_2O", "H<sub>2</sub>O")]
    public void ToHtml_ConvertsSuperscriptAndSubscript(string input, string expected)
    {
        Assert.Equal(expected, ExamMathText.ToHtml(input));
    }

    [Fact]
    public void ToHtml_EncodesHtml()
    {
        Assert.Equal("&lt;script&gt;7<sup>2</sup>", ExamMathText.ToHtml("<script>7^2"));
    }
}

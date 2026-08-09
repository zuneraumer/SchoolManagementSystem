namespace SchoolManagment.Services;

public static class GradeCalculator
{
    public static decimal CalculatePercentage(decimal obtainedMarks, decimal maxMarks)
    {
        if (maxMarks <= 0)
        {
            return 0;
        }

        return Math.Round(obtainedMarks / maxMarks * 100m, 2);
    }

    public static string CalculateGrade(decimal percentage) => percentage switch
    {
        >= 90 => "A+",
        >= 80 => "A",
        >= 70 => "B",
        >= 60 => "C",
        >= 50 => "D",
        _ => "F"
    };
}

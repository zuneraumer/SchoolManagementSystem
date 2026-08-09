namespace SchoolManagment.Models.ViewModels;

public class StudentDashboardViewModel
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string AccountStatus { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public DateTime? LastLoginAt { get; set; }
    public List<string> Subjects { get; set; } = new();
    public List<StudentMarkRowViewModel> RecentMarks { get; set; } = new();
    public decimal? OverallPercentage { get; set; }
    public string? OverallGrade { get; set; }
}

public class StudentMarkRowViewModel
{
    public string AssessmentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public decimal ObtainedMarks { get; set; }
    public decimal MaxMarks { get; set; }
    public decimal Percentage { get; set; }
    public string Grade { get; set; } = string.Empty;
    public DateTime ExamDate { get; set; }
}

public class StudentOverallResultViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public decimal? OverallPercentage { get; set; }
    public string? OverallGrade { get; set; }
    public int AssessmentCount { get; set; }
    public decimal TotalObtained { get; set; }
    public decimal TotalMax { get; set; }
}

public class StudentAssessmentResultsViewModel
{
    public string FullName { get; set; } = string.Empty;
    public List<StudentMarkRowViewModel> Marks { get; set; } = new();
}


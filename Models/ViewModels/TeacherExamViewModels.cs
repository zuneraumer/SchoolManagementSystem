using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using SchoolManagment.Models;

namespace SchoolManagment.Models.ViewModels;

public class TeacherQuestionBankFilterViewModel
{
    public string? AcademicYear { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public string? Chapter { get; set; }
    public string? Topic { get; set; }
    public string? QuestionType { get; set; }
    public string? Language { get; set; }
    public string? Difficulty { get; set; }
    public decimal? Marks { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public string SortBy { get; set; } = "CreatedAt";
    public bool SortDesc { get; set; } = true;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> QuestionTypes { get; set; } = new();
    public List<SelectListItem> Languages { get; set; } = new();
    public List<SelectListItem> Difficulties { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();
}

public class TeacherQuestionBankFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a class.")]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    [Required(ErrorMessage = "Please select a subject.")]
    [Display(Name = "Subject")]
    public int SubjectId { get; set; }

    [StringLength(100)]
    public string? Chapter { get; set; }

    [StringLength(100)]
    public string? Topic { get; set; }

    [Required]
    [Display(Name = "Question Type")]
    public string QuestionType { get; set; } = QuestionTypes.ShortAnswer;

    [Required(ErrorMessage = "Question is required.")]
    [Display(Name = "Question Text")]
    public string QuestionText { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Language")]
    public string Language { get; set; } = PaperLanguages.English;

    [Required]
    [Display(Name = "Text Direction")]
    public string TextDirection { get; set; } = "ltr";

    [Required, Range(0.01, 1000, ErrorMessage = "Marks must be greater than zero.")]
    public decimal Marks { get; set; } = 1;

    [Required, StringLength(20)]
    [Display(Name = "Difficulty")]
    public string Difficulty { get; set; } = "Medium";

    [StringLength(250)]
    [Display(Name = "Learning Outcome")]
    public string? LearningOutcome { get; set; }

    [Display(Name = "Instructions")]
    public string? Instructions { get; set; }

    public string? CorrectAnswer { get; set; }
    public string? ModelAnswer { get; set; }
    public string? Explanation { get; set; }
    public string? TeacherNotes { get; set; }

    [Display(Name = "Option Display Type")]
    public string OptionDisplayType { get; set; } = McqOptionDisplayTypes.Alphabetical;

    [Display(Name = "Correct Answer")]
    public int? CorrectOptionIndex { get; set; }

    public List<ExamPaperQuestionOptionViewModel> Options { get; set; } =
    [
        new() { OptionKey = "A", DisplayOrder = 1 },
        new() { OptionKey = "B", DisplayOrder = 2 },
        new() { OptionKey = "C", DisplayOrder = 3 },
        new() { OptionKey = "D", DisplayOrder = 4 }
    ];

    public bool IsMultipleChoice =>
        string.Equals(QuestionType, QuestionTypes.MultipleChoice, StringComparison.OrdinalIgnoreCase);

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> QuestionTypeOptions { get; set; } = new();
    public List<SelectListItem> Languages { get; set; } = new();
    public List<SelectListItem> Difficulties { get; set; } = new();
    public List<SelectListItem> OptionDisplayTypes { get; set; } = new();
}

public class TeacherExamPaperFilterViewModel
{
    public string? AcademicYear { get; set; }
    public string? Term { get; set; }
    public string? Examination { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public string? Language { get; set; }
    public string? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> Languages { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();
}

public class TeacherMarksEntryFilterViewModel
{
    public string? AcademicYear { get; set; }
    public string? Term { get; set; }
    public int? AssessmentId { get; set; }
    public int? AssessmentTypeId { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public bool Loaded { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> Assessments { get; set; } = new();
    public List<SelectListItem> AssessmentTypes { get; set; } = new();
    public List<TeacherMarkRowViewModel> Rows { get; set; } = new();

    public string? AssessmentName { get; set; }
    public decimal MaxMarks { get; set; }
    public decimal PassingMarks { get; set; }
    public string WorkflowStatus { get; set; } = ExamWorkflowStatuses.Draft;
    public bool IsLocked { get; set; }
}

public class TeacherMarkRowViewModel
{
    public int? MarkId { get; set; }
    public int StudentId { get; set; }
    public string AdmissionNo { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public decimal MaxMarks { get; set; }

    [Range(0, 1000)]
    public decimal ObtainedMarks { get; set; }

    public bool IsAbsent { get; set; }
    public bool IsExempted { get; set; }
    public string? Grade { get; set; }
    public decimal Percentage { get; set; }
    public string? Remarks { get; set; }
}

public class TeacherMarksSaveViewModel
{
    public int AssessmentId { get; set; }
    public int ClassId { get; set; }
    public int SubjectId { get; set; }
    public string Action { get; set; } = "Draft";
    public List<TeacherMarkRowViewModel> Rows { get; set; } = new();
}

public class TeacherReportFilterViewModel
{
    public string? AcademicYear { get; set; }
    public string? Examination { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public int? StudentId { get; set; }
    public string? Export { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> Students { get; set; } = new();
}

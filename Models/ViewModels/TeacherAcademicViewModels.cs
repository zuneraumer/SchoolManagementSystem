using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SchoolManagment.Models.ViewModels;

public class TeacherScopedFilterViewModel
{
    public string? AcademicYear { get; set; }
    public int? ClassId { get; set; }
    public string? Section { get; set; }
    public int? SubjectId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
}

public class LessonPlanFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = string.Empty;

    [Required]
    public int ClassId { get; set; }

    public string? Section { get; set; }

    [Required]
    public int SubjectId { get; set; }

    [StringLength(150)]
    public string? Chapter { get; set; }

    [StringLength(150)]
    public string? Topic { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Lesson Date")]
    public DateTime LessonDate { get; set; } = DateTime.Today;

    [StringLength(50)]
    public string? Duration { get; set; }

    [Display(Name = "Learning Objectives")]
    public string? LearningObjectives { get; set; }

    [Display(Name = "Teaching Method")]
    public string? TeachingMethod { get; set; }

    [Display(Name = "Resources Required")]
    public string? ResourcesRequired { get; set; }

    [Display(Name = "Lesson Description")]
    public string? LessonDescription { get; set; }

    public string? Activities { get; set; }

    [Display(Name = "Homework / Follow-up")]
    public string? HomeworkFollowUp { get; set; }

    [Display(Name = "Teacher Remarks")]
    public string? TeacherRemarks { get; set; }

    [Required]
    public string Status { get; set; } = Models.LessonPlanStatuses.Draft;

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();
}

public class LessonPlanListItemViewModel
{
    public int Id { get; set; }
    public DateTime LessonDate { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string? Chapter { get; set; }
    public string? Topic { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class HomeworkFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    [Required]
    public int ClassId { get; set; }
    public string? Section { get; set; }

    [Required]
    public int SubjectId { get; set; }

    public string? Description { get; set; }
    public string? Instructions { get; set; }

    [DataType(DataType.Date)]
    public DateTime AssignedDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(3);

    public decimal? TotalMarks { get; set; }
    public IFormFile? Attachment { get; set; }
    public string? ExistingAttachmentPath { get; set; }
    public string? ExistingAttachmentName { get; set; }
    public string Status { get; set; } = Models.HomeworkStatuses.Draft;

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();
}

public class HomeworkListItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public DateTime AssignedDate { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class AssignmentFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    [Required]
    public int ClassId { get; set; }
    public string? Section { get; set; }

    [Required]
    public int SubjectId { get; set; }

    public string? Description { get; set; }
    public string? Instructions { get; set; }

    [DataType(DataType.Date)]
    public DateTime AssignedDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(7);

    [Range(0.01, 10000)]
    public decimal MaximumMarks { get; set; } = 100;

    [Range(0, 10000)]
    public decimal PassingMarks { get; set; } = 40;

    public bool AllowLateSubmission { get; set; }
    public IFormFile? Attachment { get; set; }
    public string? ExistingAttachmentPath { get; set; }
    public string? ExistingAttachmentName { get; set; }
    public string Status { get; set; } = Models.ClassAssignmentStatuses.Draft;

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();
}

public class AssignmentListItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public DateTime AssignedDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal MaximumMarks { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class AssignmentSubmissionRowViewModel
{
    public int SubmissionId { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public DateTime? SubmittedDate { get; set; }
    public string SubmissionStatus { get; set; } = "Pending";
    public decimal? MarksObtained { get; set; }
    public string? Remarks { get; set; }
    public string? Feedback { get; set; }
    public string? AttachmentPath { get; set; }
}

public class AssignmentSubmissionsViewModel
{
    public int AssignmentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal MaximumMarks { get; set; }
    public List<AssignmentSubmissionRowViewModel> Rows { get; set; } = new();
}

public class StudyMaterialFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    [Required]
    public int ClassId { get; set; }
    public string? Section { get; set; }

    [Required]
    public int SubjectId { get; set; }

    [Required]
    public string MaterialType { get; set; } = Models.StudyMaterialTypes.Pdf;

    public string? Description { get; set; }
    public string? Chapter { get; set; }
    public string? Topic { get; set; }
    public IFormFile? UploadFile { get; set; }
    public string? ExistingFilePath { get; set; }
    public string? ExistingFileName { get; set; }
    public string? ExternalLink { get; set; }

    [DataType(DataType.Date)]
    public DateTime PublishDate { get; set; } = DateTime.Today;

    public string Status { get; set; } = Models.StudyMaterialStatuses.Draft;

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Subjects { get; set; } = new();
    public List<SelectListItem> MaterialTypes { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();
}

public class StudyMaterialListItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MaterialType { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public DateTime PublishDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? FilePath { get; set; }
    public string? ExternalLink { get; set; }
}

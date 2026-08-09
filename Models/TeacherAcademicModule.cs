using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public static class AttendanceStatuses
{
    public const string Present = "Present";
    public const string Absent = "Absent";
    public const string Late = "Late";
    public const string Leave = "Leave";
    public const string HalfDay = "Half Day";

    public static readonly string[] All = [Present, Absent, Late, Leave, HalfDay];

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && All.Contains(value, StringComparer.OrdinalIgnoreCase);
}

public static class LessonPlanStatuses
{
    public const string Draft = "Draft";
    public const string Planned = "Planned";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, Planned, Completed, Cancelled];
}

public static class HomeworkStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Closed = "Closed";
    public const string Archived = "Archived";
    public static readonly string[] All = [Draft, Published, Closed, Archived];
}

public static class ClassAssignmentStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string SubmissionOpen = "Submission Open";
    public const string SubmissionClosed = "Submission Closed";
    public const string Evaluated = "Evaluated";
    public const string Archived = "Archived";
    public static readonly string[] All =
        [Draft, Published, SubmissionOpen, SubmissionClosed, Evaluated, Archived];
}

public static class StudyMaterialStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Archived = "Archived";
    public static readonly string[] All = [Draft, Published, Archived];
}

public static class StudyMaterialTypes
{
    public const string Pdf = "PDF";
    public const string Word = "Word Document";
    public const string PowerPoint = "PowerPoint";
    public const string Excel = "Excel";
    public const string Image = "Image";
    public const string VideoLink = "Video Link";
    public const string WebsiteLink = "Website Link";
    public const string Notes = "Notes";
    public const string Other = "Other";

    public static readonly string[] All =
        [Pdf, Word, PowerPoint, Excel, Image, VideoLink, WebsiteLink, Notes, Other];
}

public class TeacherAttendanceSession
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime AttendanceDate { get; set; }

    public int TeacherId { get; set; }
    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    public int SubjectId { get; set; }

    public bool IsSubmitted { get; set; }
    public bool IsLocked { get; set; }

    [StringLength(450)]
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(450)]
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }

    public bool IsDeleted { get; set; }

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
    public ICollection<TeacherAttendanceRecord> Records { get; set; } = new List<TeacherAttendanceRecord>();
}

public class TeacherAttendanceRecord
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public int StudentId { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = AttendanceStatuses.Present;

    [StringLength(250)]
    public string? Remarks { get; set; }

    public TeacherAttendanceSession? Session { get; set; }
    public Student? Student { get; set; }
}

public class LessonPlan
{
    public int Id { get; set; }
    public int TeacherId { get; set; }

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    public int SubjectId { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(150)]
    public string? Chapter { get; set; }

    [StringLength(150)]
    public string? Topic { get; set; }

    [DataType(DataType.Date)]
    public DateTime LessonDate { get; set; } = DateTime.Today;

    [StringLength(50)]
    public string? Duration { get; set; }

    public string? LearningObjectives { get; set; }
    public string? TeachingMethod { get; set; }
    public string? ResourcesRequired { get; set; }
    public string? LessonDescription { get; set; }
    public string? Activities { get; set; }
    public string? HomeworkFollowUp { get; set; }
    public string? TeacherRemarks { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = LessonPlanStatuses.Draft;

    [StringLength(450)]
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [StringLength(450)]
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
}

public class ClassHomework
{
    public int Id { get; set; }
    public int TeacherId { get; set; }

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    public int SubjectId { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
    public string? Instructions { get; set; }

    [DataType(DataType.Date)]
    public DateTime AssignedDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(3);

    [Column(TypeName = "decimal(18,2)")]
    public decimal? TotalMarks { get; set; }

    [StringLength(260)]
    public string? AttachmentPath { get; set; }

    [StringLength(200)]
    public string? AttachmentOriginalName { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = HomeworkStatuses.Draft;

    [StringLength(450)]
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [StringLength(450)]
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
    public ICollection<HomeworkSubmission> Submissions { get; set; } = new List<HomeworkSubmission>();
}

public class HomeworkSubmission
{
    public int Id { get; set; }
    public int HomeworkId { get; set; }
    public int StudentId { get; set; }

    public DateTime? SubmissionDate { get; set; }

    [Required, StringLength(30)]
    public string SubmissionStatus { get; set; } = "Pending";

    [Column(TypeName = "decimal(18,2)")]
    public decimal? Marks { get; set; }

    [StringLength(500)]
    public string? TeacherFeedback { get; set; }

    [StringLength(260)]
    public string? AttachmentPath { get; set; }

    public ClassHomework? Homework { get; set; }
    public Student? Student { get; set; }
}

public class ClassAssignment
{
    public int Id { get; set; }
    public int TeacherId { get; set; }

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    public int SubjectId { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
    public string? Instructions { get; set; }

    [DataType(DataType.Date)]
    public DateTime AssignedDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(7);

    [Column(TypeName = "decimal(18,2)")]
    public decimal MaximumMarks { get; set; } = 100;

    [Column(TypeName = "decimal(18,2)")]
    public decimal PassingMarks { get; set; } = 40;

    public bool AllowLateSubmission { get; set; }

    [StringLength(260)]
    public string? AttachmentPath { get; set; }

    [StringLength(200)]
    public string? AttachmentOriginalName { get; set; }

    [Required, StringLength(30)]
    public string Status { get; set; } = ClassAssignmentStatuses.Draft;

    [StringLength(450)]
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [StringLength(450)]
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
    public ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
}

public class AssignmentSubmission
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public int StudentId { get; set; }

    public DateTime? SubmittedDate { get; set; }

    [Required, StringLength(30)]
    public string SubmissionStatus { get; set; } = "Pending";

    [Column(TypeName = "decimal(18,2)")]
    public decimal? MarksObtained { get; set; }

    [StringLength(250)]
    public string? Remarks { get; set; }

    [StringLength(500)]
    public string? Feedback { get; set; }

    [StringLength(260)]
    public string? AttachmentPath { get; set; }

    [StringLength(200)]
    public string? AttachmentOriginalName { get; set; }

    public ClassAssignment? Assignment { get; set; }
    public Student? Student { get; set; }
}

public class StudyMaterial
{
    public int Id { get; set; }
    public int TeacherId { get; set; }

    [Required, StringLength(20)]
    public string AcademicYear { get; set; } = string.Empty;

    public int ClassId { get; set; }

    [StringLength(20)]
    public string? Section { get; set; }

    public int SubjectId { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string MaterialType { get; set; } = StudyMaterialTypes.Pdf;

    public string? Description { get; set; }

    [StringLength(150)]
    public string? Chapter { get; set; }

    [StringLength(150)]
    public string? Topic { get; set; }

    [StringLength(260)]
    public string? FilePath { get; set; }

    [StringLength(200)]
    public string? FileOriginalName { get; set; }

    [StringLength(500)]
    public string? ExternalLink { get; set; }

    [DataType(DataType.Date)]
    public DateTime PublishDate { get; set; } = DateTime.Today;

    [Required, StringLength(20)]
    public string Status { get; set; } = StudyMaterialStatuses.Draft;

    [StringLength(450)]
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [StringLength(450)]
    public string? ModifiedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
}

public class TeacherAuditLog
{
    public long Id { get; set; }

    public int? TeacherId { get; set; }

    [Required, StringLength(100)]
    public string Action { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string EntityType { get; set; } = string.Empty;

    public int? EntityId { get; set; }

    [StringLength(1000)]
    public string? Details { get; set; }

    [StringLength(450)]
    public string? PerformedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public class Mark
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Student")]
    public int StudentId { get; set; }

    [Required]
    [Display(Name = "Subject")]
    public int SubjectId { get; set; }

    [Required]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [Required]
    [Display(Name = "Assessment")]
    public int AssessmentId { get; set; }

    [Required]
    [Range(0, 1000)]
    [Display(Name = "Obtained Marks")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal ObtainedMarks { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Percentage { get; set; }

    [Required, StringLength(10)]
    public string Grade { get; set; } = "F";

    [Display(Name = "Absent")]
    public bool IsAbsent { get; set; }

    [Display(Name = "Exempted")]
    public bool IsExempted { get; set; }

    [Display(Name = "Not Applicable")]
    public bool IsNotApplicable { get; set; }

    [StringLength(250)]
    public string? Remarks { get; set; }

    [StringLength(250)]
    [Display(Name = "Teacher Comments")]
    public string? TeacherComments { get; set; }

    [Required, StringLength(30)]
    public string WorkflowStatus { get; set; } = ExamWorkflowStatuses.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [StringLength(100)]
    [Display(Name = "Exam Name")]
    public string ExamName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Exam Date")]
    public DateTime ExamDate { get; set; } = DateTime.Today;

    [ForeignKey(nameof(StudentId))]
    public Student? Student { get; set; }

    [ForeignKey(nameof(SubjectId))]
    public Subject? Subject { get; set; }

    [ForeignKey(nameof(ClassId))]
    public SchoolClass? Class { get; set; }

    [ForeignKey(nameof(AssessmentId))]
    public Assessment? Assessment { get; set; }
}

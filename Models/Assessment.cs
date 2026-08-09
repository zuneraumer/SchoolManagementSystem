using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public class Assessment
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Assessment Name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Legacy type name kept for compatibility; prefer AssessmentTypeId.</summary>
    [Required, StringLength(50)]
    [Display(Name = "Assessment Type")]
    public string AssessmentType { get; set; } = "Exam";

    public int? AssessmentTypeId { get; set; }

    [Required]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [Required]
    [Display(Name = "Subject")]
    public int SubjectId { get; set; }

    [StringLength(20)]
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = string.Empty;

    [StringLength(50)]
    public string Term { get; set; } = string.Empty;

    [Required]
    [Range(1, 1000)]
    [Display(Name = "Maximum Marks")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal MaxMarks { get; set; } = 100;

    [Range(0, 1000)]
    [Display(Name = "Passing Marks")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal PassingMarks { get; set; } = 40;

    [Range(0, 100)]
    [Display(Name = "Weightage %")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Weightage { get; set; }

    [Display(Name = "Included in final result")]
    public bool IncludedInFinalResult { get; set; } = true;

    [DataType(DataType.Date)]
    [Display(Name = "Assessment Date")]
    public DateTime AssessmentDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    [Display(Name = "Result Publication Date")]
    public DateTime? ResultPublicationDate { get; set; }

    /// <summary>Profile Active/Inactive for listing.</summary>
    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    /// <summary>Marks workflow: Draft → … → Published → Locked.</summary>
    [Required, StringLength(30)]
    [Display(Name = "Marks Status")]
    public string MarksWorkflowStatus { get; set; } = ExamWorkflowStatuses.Draft;

    public int DisplayOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [ForeignKey(nameof(AssessmentTypeId))]
    public AssessmentType? AssessmentTypeRef { get; set; }

    [ForeignKey(nameof(ClassId))]
    public SchoolClass? Class { get; set; }

    [ForeignKey(nameof(SubjectId))]
    public Subject? Subject { get; set; }

    public ICollection<Mark> Marks { get; set; } = new List<Mark>();
}

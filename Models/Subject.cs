using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public class Subject
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Subject Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Subject Code")]
    public string? Code { get; set; }

    [StringLength(250)]
    public string? Description { get; set; }

    [Required]
    [Range(1, 1000)]
    [Display(Name = "Default Max Marks")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal MaxMarks { get; set; } = 100;

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<ClassSubject> ClassSubjects { get; set; } = new List<ClassSubject>();
    public ICollection<StudentSubject> StudentSubjects { get; set; } = new List<StudentSubject>();
    public ICollection<Mark> Marks { get; set; } = new List<Mark>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

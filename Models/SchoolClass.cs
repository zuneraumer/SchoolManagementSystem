using System.ComponentModel.DataAnnotations;

namespace SchoolManagment.Models;

public class SchoolClass
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Class Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Code / Section")]
    public string? Section { get; set; }

    [StringLength(250)]
    public string? Description { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    [Display(Name = "Created At")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Updated At")]
    public DateTime? UpdatedAt { get; set; }

    public ICollection<ClassSubject> ClassSubjects { get; set; } = new List<ClassSubject>();
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Mark> Marks { get; set; } = new List<Mark>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

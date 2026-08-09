using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public class Teacher
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Employee Code")]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Gender { get; set; } = "Male";

    [EmailAddress, StringLength(100)]
    public string? Email { get; set; }

    [Phone, StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(100)]
    public string? Department { get; set; }

    [StringLength(100)]
    public string? Designation { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Joining Date")]
    public DateTime JoiningDate { get; set; } = DateTime.Today;

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [StringLength(100)]
    [Display(Name = "Username")]
    public string? UserName { get; set; }

    [StringLength(450)]
    public string? IdentityUserId { get; set; }

    public ICollection<TeacherClassSubject> Assignments { get; set; } = new List<TeacherClassSubject>();

    [NotMapped]
    public string FullName => $"{FirstName} {LastName}".Trim();
}

/// <summary>Teacher assignment to a class + subject for a given academic year.</summary>
public class TeacherClassSubject
{
    public int Id { get; set; }

    public int TeacherId { get; set; }
    public int ClassId { get; set; }
    public int SubjectId { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Room { get; set; }

    [Display(Name = "Periods Per Week")]
    public int? PeriodsPerWeek { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Teacher? Teacher { get; set; }
    public SchoolClass? Class { get; set; }
    public Subject? Subject { get; set; }
}

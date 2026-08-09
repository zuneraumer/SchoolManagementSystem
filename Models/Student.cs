using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SchoolManagment.Models;

public class Student
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Registration Number")]
    public string RollNumber { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Gender { get; set; } = "Male";

    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime? DateOfBirth { get; set; }

    [EmailAddress, StringLength(100)]
    [Display(Name = "Email (optional)")]
    public string? Email { get; set; }

    [Phone, StringLength(20)]
    [Display(Name = "Phone Number")]
    public string? Phone { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(100)]
    [Display(Name = "Guardian / Parent Name")]
    public string? GuardianName { get; set; }

    [Phone, StringLength(20)]
    [Display(Name = "Guardian / Parent Phone")]
    public string? GuardianPhone { get; set; }

    [Required]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Admission Date")]
    public DateTime AdmissionDate { get; set; } = DateTime.Today;

    [Required, StringLength(20)]
    public string Status { get; set; } = RecordStatus.Active;

    [Display(Name = "Created At")]
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Updated At")]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Login username (unique). Null when login is not enabled.</summary>
    [StringLength(100)]
    [Display(Name = "Username")]
    public string? UserName { get; set; }

    /// <summary>Linked ASP.NET Identity user id.</summary>
    [StringLength(450)]
    public string? IdentityUserId { get; set; }

    [ForeignKey(nameof(ClassId))]
    public SchoolClass? Class { get; set; }

    public ICollection<StudentSubject> StudentSubjects { get; set; } = new List<StudentSubject>();
    public ICollection<Mark> Marks { get; set; } = new List<Mark>();

    [NotMapped]
    [Display(Name = "Full Name")]
    public string FullName => $"{FirstName} {LastName}";

    [NotMapped]
    public bool HasLoginAccount => !string.IsNullOrEmpty(IdentityUserId);
}

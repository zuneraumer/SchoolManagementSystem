using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SchoolManagment.Models.ViewModels;

public class StudentFormViewModel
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

    [Display(Name = "Subjects")]
    public List<int> SelectedSubjectIds { get; set; } = new();

    // --- Account credentials (admin-managed) ---

    [Display(Name = "Enable student login")]
    public bool EnableLogin { get; set; }

    [StringLength(100)]
    [Display(Name = "Username")]
    public string? UserName { get; set; }

    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6)]
    [Display(Name = "Temporary Password")]
    public string? TemporaryPassword { get; set; }

    [DataType(DataType.Password)]
    [Display(Name = "Confirm Temporary Password")]
    [Compare(nameof(TemporaryPassword), ErrorMessage = "Passwords do not match.")]
    public string? ConfirmTemporaryPassword { get; set; }

    [Display(Name = "Force password change on next login")]
    public bool MustChangePassword { get; set; } = true;

    [Display(Name = "Reset password")]
    public bool ResetPassword { get; set; }

    public bool HasExistingLogin { get; set; }
    public string? ExistingUserName { get; set; }
    public bool? ExistingMustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public IEnumerable<SelectListItem> Classes { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Subjects { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> StatusOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> GenderOptions { get; set; } = Enumerable.Empty<SelectListItem>();
}

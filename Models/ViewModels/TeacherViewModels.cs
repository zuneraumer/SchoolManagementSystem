using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using SchoolManagment.Models;

namespace SchoolManagment.Models.ViewModels;

public class TeacherFormViewModel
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

    [Display(Name = "Enable teacher login")]
    public bool EnableLogin { get; set; } = true;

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

    [Display(Name = "Must change password on next login")]
    public bool MustChangePassword { get; set; } = true;

    [Display(Name = "Reset password")]
    public bool ResetPassword { get; set; }

    public bool HasExistingLogin { get; set; }
    public string? ExistingUserName { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public IEnumerable<SelectListItem> StatusOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> GenderOptions { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class TeacherAssignmentFormViewModel
{
    public int TeacherId { get; set; }
    public string TeacherName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Class")]
    public int ClassId { get; set; }

    [Required]
    [Display(Name = "Subject")]
    public int SubjectId { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Academic Year")]
    public string AcademicYear { get; set; } = DateTime.Today.Year + "-" + (DateTime.Today.Year + 1);

    [StringLength(50)]
    public string? Room { get; set; }

    [Display(Name = "Periods Per Week")]
    [Range(1, 40)]
    public int? PeriodsPerWeek { get; set; }

    public IEnumerable<SelectListItem> Classes { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Subjects { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class TeacherDashboardViewModel
{
    public int TeacherId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string Gender { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Designation { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public DateTime JoiningDate { get; set; }
    public string UserName { get; set; } = "-";
    public string AccountStatus { get; set; } = "Active";
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime? LastLoginAt { get; set; }

    public int AssignedClassesCount { get; set; }
    public int AssignedSubjectsCount { get; set; }
    public int TotalStudents { get; set; }
    public int UpcomingExams { get; set; }
    public int PendingMarksSubmission { get; set; }

    public List<TeacherAssignmentRowViewModel> Assignments { get; set; } = new();
    public List<TeacherStudentRowViewModel> RecentStudents { get; set; } = new();
}

public class TeacherAssignmentRowViewModel
{
    public int AssignmentId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string? Section { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public string? Room { get; set; }
    public int? PeriodsPerWeek { get; set; }
    public int StudentCount { get; set; }
    public int ClassId { get; set; }
    public int SubjectId { get; set; }
}

public class TeacherStudentRowViewModel
{
    public int StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string Gender { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
}

public class TeacherProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Designation { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string Gender { get; set; } = string.Empty;
    public DateTime JoiningDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string UserName { get; set; } = "-";
    public DateTime? LastLoginAt { get; set; }
    public List<TeacherAssignmentRowViewModel> Assignments { get; set; } = new();
}

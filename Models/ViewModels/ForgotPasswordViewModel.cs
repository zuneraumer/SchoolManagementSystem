using System.ComponentModel.DataAnnotations;

namespace SchoolManagment.Models.ViewModels;

public class ForgotPasswordViewModel
{
    [Required, EmailAddress]
    [Display(Name = "Admin Email")]
    public string Email { get; set; } = string.Empty;
}

public class StudentForgotPasswordViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;
}

public class DevResetPasswordViewModel
{
    /// <summary>Email (admin) or username (student) used to locate the account.</summary>
    [Required]
    [Display(Name = "Account")]
    public string AccountIdentifier { get; set; } = string.Empty;

    [Required]
    public string AccountRole { get; set; } = "Admin";

    [Required, DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>One-time token issued by the forgot-password step (development only).</summary>
    [Required]
    public string ResetToken { get; set; } = string.Empty;
}

using System.ComponentModel.DataAnnotations;

namespace SchoolManagment.Models.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Email, username, or registration number is required.")]
    [Display(Name = "Email, username, or registration number")]
    [StringLength(256)]
    public string Identifier { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }
}

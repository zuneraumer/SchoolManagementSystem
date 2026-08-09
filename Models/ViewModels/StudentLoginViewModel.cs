using System.ComponentModel.DataAnnotations;

namespace SchoolManagment.Models.ViewModels;

public class StudentLoginViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Username")]
    public string UserName { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }
}

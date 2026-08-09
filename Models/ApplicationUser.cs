using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SchoolManagment.Models;

public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>When true, user must change password before accessing the rest of the app.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Login enabled. Disabled accounts cannot sign in.</summary>
    public bool IsEnabled { get; set; } = true;

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

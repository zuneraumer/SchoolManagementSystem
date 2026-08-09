using System.ComponentModel.DataAnnotations;

namespace SchoolManagment.Models.ViewModels;

public class EmailTemplateFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Template Key")]
    public string TemplateKey { get; set; } = string.Empty;

    [Required, StringLength(200)]
    [Display(Name = "Template Name")]
    public string TemplateName { get; set; } = string.Empty;

    [Required, StringLength(300)]
    public string Subject { get; set; } = string.Empty;

    [Required, Display(Name = "HTML Body")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "Plain Text Body")]
    public string? PlainTextBody { get; set; }

    [Display(Name = "Available Variables")]
    public string? AvailableVariables { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class EmailTemplatePreviewViewModel
{
    public int Id { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? PlainTextBody { get; set; }
    public List<string> MissingVariables { get; set; } = new();
}

public class EmailConfigurationFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    [Display(Name = "SMTP Host")]
    public string SmtpHost { get; set; } = string.Empty;

    [Range(1, 65535)]
    [Display(Name = "SMTP Port")]
    public int SmtpPort { get; set; } = 587;

    [Required, StringLength(200)]
    public string Username { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string? Password { get; set; }

    [Required, EmailAddress, StringLength(200)]
    [Display(Name = "From Email")]
    public string FromEmail { get; set; } = string.Empty;

    [Required, StringLength(200)]
    [Display(Name = "From Name")]
    public string FromName { get; set; } = "School Management System";

    [Display(Name = "Enable SSL")]
    public bool EnableSsl { get; set; } = true;

    [Display(Name = "Active configuration")]
    public bool IsActive { get; set; } = true;

    public bool HasPassword { get; set; }
    public string? ConfigSourceHint { get; set; }
}

public class SendTestEmailViewModel
{
    [Required, EmailAddress]
    [Display(Name = "Test recipient")]
    public string ToEmail { get; set; } = string.Empty;
}

public class EmailScheduleFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    [Display(Name = "Schedule Name")]
    public string ScheduleName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Template Key")]
    public string TemplateKey { get; set; } = EmailTemplateKeys.GeneralNotification;

    [Display(Name = "Enabled")]
    public bool IsEnabled { get; set; }

    [Required]
    public string Frequency { get; set; } = EmailScheduleFrequencies.Daily;

    [Required, Display(Name = "Scheduled Time")]
    public TimeSpan ScheduledTime { get; set; } = new(9, 0, 0);

    [Required, StringLength(100)]
    [Display(Name = "Time Zone")]
    public string TimeZone { get; set; } = "UTC";

    [Display(Name = "Day of Week")]
    public DayOfWeek? DayOfWeek { get; set; }

    [Range(1, 28)]
    [Display(Name = "Day of Month")]
    public int? DayOfMonth { get; set; }

    public DateTime? NextRunAt { get; set; }
    public DateTime? LastRunAt { get; set; }
}

public class UnifiedForgotPasswordViewModel
{
    [Required, StringLength(200)]
    [Display(Name = "Email or Username")]
    public string Identifier { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Account Type")]
    public string AccountType { get; set; } = "Admin";
}

public class ResetPasswordViewModel
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

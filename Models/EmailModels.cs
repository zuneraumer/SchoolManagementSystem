namespace SchoolManagment.Models;

public static class EmailTemplateKeys
{
    public const string ForgotPassword = "ForgotPassword";
    public const string StudentAccountCreated = "StudentAccountCreated";
    public const string PasswordChanged = "PasswordChanged";
    public const string MarksPublished = "MarksPublished";
    public const string GeneralNotification = "GeneralNotification";
}

public static class EmailQueueStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}

public static class EmailScheduleFrequencies
{
    public const string Daily = "Daily";
    public const string Weekly = "Weekly";
    public const string Monthly = "Monthly";

    public static readonly string[] All = [Daily, Weekly, Monthly];
}

public class EmailTemplate
{
    public int Id { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? PlainTextBody { get; set; }
    public string? AvailableVariables { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class EmailConfiguration
{
    public int Id { get; set; }
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    /// <summary>Data-Protection encrypted SMTP password. Never expose.</summary>
    public string EncryptedPassword { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "School Management System";
    public bool EnableSsl { get; set; } = true;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class EmailScheduleSetting
{
    public int Id { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
    public string ScheduleName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Frequency { get; set; } = EmailScheduleFrequencies.Daily;
    public TimeSpan ScheduledTime { get; set; } = new(9, 0, 0);
    public string TimeZone { get; set; } = "UTC";
    public DayOfWeek? DayOfWeek { get; set; }
    public int? DayOfMonth { get; set; }
    public DateTime? NextRunAt { get; set; }
    public DateTime? LastRunAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class EmailQueueItem
{
    public long Id { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string? Cc { get; set; }
    public string? Bcc { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? PlainTextBody { get; set; }
    public string? TemplateKey { get; set; }
    public string? RelatedUserId { get; set; }
    public string Status { get; set; } = EmailQueueStatuses.Pending;
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime ScheduledAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class PasswordResetToken
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EmailAuditLog
{
    public long Id { get; set; }
    public string Action { get; set; } = string.Empty;

    /// <summary>Role code for the actor: "0" = Admin, "1" = Student.</summary>
    public string? ActorUserId { get; set; }

    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

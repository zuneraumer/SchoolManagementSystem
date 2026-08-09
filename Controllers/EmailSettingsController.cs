using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Models.ViewModels;
using SchoolManagment.Services.Email;

namespace SchoolManagment.Controllers;

[Authorize(Roles = "Admin")]
public class EmailSettingsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ISmtpCredentialProtector _protector;
    private readonly IEmailConfigurationResolver _resolver;
    private readonly IEmailDeliveryService _delivery;
    private readonly IEmailQueueService _queue;
    private readonly IConfiguration _configuration;

    public EmailSettingsController(
        ApplicationDbContext db,
        ISmtpCredentialProtector protector,
        IEmailConfigurationResolver resolver,
        IEmailDeliveryService delivery,
        IEmailQueueService queue,
        IConfiguration configuration)
    {
        _db = db;
        _protector = protector;
        _resolver = resolver;
        _delivery = delivery;
        _queue = queue;
        _configuration = configuration;
    }

    public async Task<IActionResult> Index()
    {
        var resolved = await _resolver.ResolveAsync();
        ViewBag.ResolvedSource = resolved?.Source ?? "None";
        ViewBag.PriorityNote =
            "Priority: when all required SMTP_* environment variables are set, they override the database configuration.";
        return View();
    }

    public async Task<IActionResult> Configuration()
    {
        var config = await _db.EmailConfigurations.OrderByDescending(c => c.IsActive).FirstOrDefaultAsync();
        var model = config is null
            ? new EmailConfigurationFormViewModel()
            : new EmailConfigurationFormViewModel
            {
                Id = config.Id,
                SmtpHost = config.SmtpHost,
                SmtpPort = config.SmtpPort,
                Username = config.Username,
                FromEmail = config.FromEmail,
                FromName = config.FromName,
                EnableSsl = config.EnableSsl,
                IsActive = config.IsActive,
                HasPassword = !string.IsNullOrEmpty(config.EncryptedPassword)
            };

        var resolved = await _resolver.ResolveAsync();
        model.ConfigSourceHint = resolved is null
            ? "No active SMTP source. Configure environment variables or save an active database configuration."
            : $"Active source: {resolved.Source} (password never displayed).";
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Configuration(EmailConfigurationFormViewModel model)
    {
        if (model.Id == 0 && string.IsNullOrWhiteSpace(model.Password))
        {
            ModelState.AddModelError(nameof(model.Password), "Password is required for a new configuration.");
        }

        var mismatch = DescribeSmtpMismatch(model.SmtpHost, model.Username);
        if (mismatch is not null)
        {
            ModelState.AddModelError(string.Empty, mismatch);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        EmailConfiguration entity;
        if (model.Id == 0)
        {
            entity = new EmailConfiguration { CreatedAt = DateTime.UtcNow };
            _db.EmailConfigurations.Add(entity);
        }
        else
        {
            entity = await _db.EmailConfigurations.FindAsync(model.Id)
                ?? throw new InvalidOperationException("Configuration not found.");
        }

        if (model.IsActive)
        {
            var others = await _db.EmailConfigurations.Where(c => c.IsActive && c.Id != model.Id).ToListAsync();
            foreach (var other in others)
            {
                other.IsActive = false;
                other.UpdatedAt = DateTime.UtcNow;
            }
        }

        entity.SmtpHost = model.SmtpHost.Trim();
        entity.SmtpPort = model.SmtpPort;
        entity.Username = model.Username.Trim();
        entity.FromEmail = model.FromEmail.Trim();
        entity.FromName = model.FromName.Trim();
        entity.EnableSsl = model.EnableSsl;
        entity.IsActive = model.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            entity.EncryptedPassword = _protector.Encrypt(model.Password);
        }
        else if (string.IsNullOrEmpty(entity.EncryptedPassword))
        {
            ModelState.AddModelError(nameof(model.Password), "Password is required.");
            return View(model);
        }

        _db.EmailAuditLogs.Add(new EmailAuditLog
        {
            Action = "EmailConfigurationSaved",
            ActorUserId = AuditActorCodes.Admin,
            Details = $"Host={entity.SmtpHost}; From={entity.FromEmail}; Active={entity.IsActive}",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = "Email configuration saved. Password is stored encrypted and is never displayed.";
        return RedirectToAction(nameof(Configuration));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTestEmail(SendTestEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Enter a valid test email address.";
            return RedirectToAction(nameof(Configuration));
        }

        var active = await _resolver.ResolveAsync();
        var mismatch = active is null
            ? "Email is not configured."
            : DescribeSmtpMismatch(active.Host, active.Username);

        if (mismatch is not null)
        {
            TempData["Error"] = mismatch;
            return RedirectToAction(nameof(Configuration));
        }

        try
        {
            await _delivery.SendAsync(
                model.ToEmail.Trim(),
                "School Management System — Test Email",
                "<p>This is a test email from the School Management System.</p>",
                "This is a test email from the School Management System.");

            _db.EmailAuditLogs.Add(new EmailAuditLog
            {
                Action = "TestEmailSent",
                ActorUserId = AuditActorCodes.Admin,
                Details = "Test email requested",
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = "Test email sent successfully.";
        }
        catch (Exception ex)
        {
            var detail = ex is System.Net.Mail.SmtpException smtp
                ? smtp.Message
                : "Authentication or connection failed.";
            TempData["Error"] =
                $"Failed to send test email: {detail} " +
                "For Gmail use host smtp.gmail.com and a Google App Password (not your normal Gmail password). Credentials are not logged.";
        }

        return RedirectToAction(nameof(Configuration));
    }

    /// <summary>Returns a user-facing warning when host and username clearly do not belong together.</summary>
    private static string? DescribeSmtpMismatch(string? host, string? username)
    {
        host = (host ?? string.Empty).Trim().ToLowerInvariant();
        username = (username ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(username))
        {
            return null;
        }

        var isEtherealHost = host.Contains("ethereal.email", StringComparison.Ordinal);
        var isGmailUser = username.EndsWith("@gmail.com", StringComparison.Ordinal)
            || username.EndsWith("@googlemail.com", StringComparison.Ordinal);
        var isGmailHost = host is "smtp.gmail.com" or "smtp.google.com";

        if (isEtherealHost && isGmailUser)
        {
            return "SMTP Host is Ethereal, but Username is a Gmail address. " +
                   "Either use Ethereal’s own username/password from ethereal.email, " +
                   "or change Host to smtp.gmail.com and use a Google App Password.";
        }

        if (isGmailHost && !isGmailUser && username.Contains('@', StringComparison.Ordinal))
        {
            return "SMTP Host is Gmail, but Username does not look like a Gmail address.";
        }

        return null;
    }

    public async Task<IActionResult> Schedules()
    {
        var items = await _db.EmailScheduleSettings.OrderBy(s => s.ScheduleName).ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> CreateSchedule()
    {
        await PopulateTemplateKeysAsync();
        return View(new EmailScheduleFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSchedule(EmailScheduleFormViewModel model)
    {
        await PopulateTemplateKeysAsync();
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var entity = MapSchedule(model);
        entity.CreatedAt = DateTime.UtcNow;
        entity.NextRunAt = EmailScheduleCalculator.CalculateNextRunUtc(
            entity.Frequency, entity.ScheduledTime, entity.TimeZone, entity.DayOfWeek, entity.DayOfMonth);
        _db.EmailScheduleSettings.Add(entity);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Schedule created.";
        return RedirectToAction(nameof(Schedules));
    }

    public async Task<IActionResult> EditSchedule(int id)
    {
        var entity = await _db.EmailScheduleSettings.FindAsync(id);
        if (entity is null) return NotFound();
        await PopulateTemplateKeysAsync();
        return View(MapSchedule(entity));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSchedule(int id, EmailScheduleFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        await PopulateTemplateKeysAsync();
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var entity = await _db.EmailScheduleSettings.FindAsync(id);
        if (entity is null) return NotFound();

        entity.ScheduleName = model.ScheduleName.Trim();
        entity.TemplateKey = model.TemplateKey.Trim();
        entity.IsEnabled = model.IsEnabled;
        entity.Frequency = model.Frequency;
        entity.ScheduledTime = model.ScheduledTime;
        entity.TimeZone = model.TimeZone.Trim();
        entity.DayOfWeek = model.DayOfWeek;
        entity.DayOfMonth = model.DayOfMonth;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.NextRunAt = EmailScheduleCalculator.CalculateNextRunUtc(
            entity.Frequency, entity.ScheduledTime, entity.TimeZone, entity.DayOfWeek, entity.DayOfMonth);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Schedule updated.";
        return RedirectToAction(nameof(Schedules));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendScheduleTest(int id)
    {
        var schedule = await _db.EmailScheduleSettings.FindAsync(id);
        if (schedule is null) return NotFound();

        var adminEmail = _configuration["ADMIN_EMAIL"] ?? _configuration["Seed:AdminEmail"] ?? "admin@school.com";
        try
        {
            await _queue.EnqueueTemplateAsync(
                schedule.TemplateKey,
                adminEmail,
                new Dictionary<string, string>
                {
                    ["UserName"] = "Administrator",
                    ["StudentName"] = "Administrator",
                    ["SchoolName"] = _configuration["SMTP_FROM_NAME"] ?? "School Management System",
                    ["ResetUrl"] = "",
                    ["ExpirationMinutes"] = ""
                },
                idempotencyKey: $"scheduletest:{schedule.Id}:{DateTime.UtcNow:yyyyMMddHHmmss}");
            TempData["Success"] = "Test email queued for immediate processing.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Schedules));
    }

    public async Task<IActionResult> Queue(string? status)
    {
        ViewBag.Status = status;
        var query = _db.EmailQueue.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(q => q.Status == status);
        }

        var items = await query.OrderByDescending(q => q.Id).Take(200).ToListAsync();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryQueueItem(long id)
    {
        try
        {
            await _queue.RetryAsync(id);
            TempData["Success"] = "Email queued for retry.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Queue));
    }

    private async Task PopulateTemplateKeysAsync()
    {
        ViewBag.TemplateKeys = await _db.EmailTemplates
            .Where(t => t.IsActive)
            .OrderBy(t => t.TemplateName)
            .Select(t => new SelectListItem { Value = t.TemplateKey, Text = $"{t.TemplateName} ({t.TemplateKey})" })
            .ToListAsync();
        ViewBag.Frequencies = EmailScheduleFrequencies.All
            .Select(f => new SelectListItem { Value = f, Text = f });
    }

    private static EmailScheduleSetting MapSchedule(EmailScheduleFormViewModel model) => new()
    {
        Id = model.Id,
        ScheduleName = model.ScheduleName.Trim(),
        TemplateKey = model.TemplateKey.Trim(),
        IsEnabled = model.IsEnabled,
        Frequency = model.Frequency,
        ScheduledTime = model.ScheduledTime,
        TimeZone = model.TimeZone.Trim(),
        DayOfWeek = model.DayOfWeek,
        DayOfMonth = model.DayOfMonth
    };

    private static EmailScheduleFormViewModel MapSchedule(EmailScheduleSetting entity) => new()
    {
        Id = entity.Id,
        ScheduleName = entity.ScheduleName,
        TemplateKey = entity.TemplateKey,
        IsEnabled = entity.IsEnabled,
        Frequency = entity.Frequency,
        ScheduledTime = entity.ScheduledTime,
        TimeZone = entity.TimeZone,
        DayOfWeek = entity.DayOfWeek,
        DayOfMonth = entity.DayOfMonth,
        NextRunAt = entity.NextRunAt,
        LastRunAt = entity.LastRunAt
    };
}

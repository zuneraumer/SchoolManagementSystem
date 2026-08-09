using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services.Email;

public class ResolvedSmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "School Management System";
    public bool EnableSsl { get; set; } = true;
    public string Source { get; set; } = "None";
}

public interface IEmailConfigurationResolver
{
    Task<ResolvedSmtpSettings?> ResolveAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Priority: when all required SMTP_* environment variables are set, they win.
/// Otherwise the active EmailConfigurations row is used.
/// </summary>
public class EmailConfigurationResolver : IEmailConfigurationResolver
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ISmtpCredentialProtector _protector;

    public EmailConfigurationResolver(
        ApplicationDbContext db,
        IConfiguration configuration,
        ISmtpCredentialProtector protector)
    {
        _db = db;
        _configuration = configuration;
        _protector = protector;
    }

    public async Task<ResolvedSmtpSettings?> ResolveAsync(CancellationToken cancellationToken = default)
    {
        var envHost = _configuration["SMTP_HOST"];
        var envPort = _configuration["SMTP_PORT"];
        var envUser = _configuration["SMTP_USERNAME"];
        var envPass = _configuration["SMTP_PASSWORD"];
        var envFrom = _configuration["SMTP_FROM_EMAIL"];

        if (!string.IsNullOrWhiteSpace(envHost)
            && !string.IsNullOrWhiteSpace(envPort)
            && !string.IsNullOrWhiteSpace(envUser)
            && !string.IsNullOrWhiteSpace(envPass)
            && !string.IsNullOrWhiteSpace(envFrom))
        {
            return new ResolvedSmtpSettings
            {
                Host = envHost.Trim(),
                Port = int.TryParse(envPort, out var p) ? p : 587,
                Username = envUser.Trim(),
                Password = envPass,
                FromEmail = envFrom.Trim(),
                FromName = _configuration["SMTP_FROM_NAME"] ?? "School Management System",
                EnableSsl = !string.Equals(_configuration["SMTP_ENABLE_SSL"], "false", StringComparison.OrdinalIgnoreCase),
                Source = "Environment"
            };
        }

        var config = await _db.EmailConfigurations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsActive, cancellationToken);

        if (config is null)
        {
            return null;
        }

        string password;
        try
        {
            password = _protector.Decrypt(config.EncryptedPassword);
        }
        catch
        {
            return null;
        }

        return new ResolvedSmtpSettings
        {
            Host = config.SmtpHost,
            Port = config.SmtpPort,
            Username = config.Username,
            Password = password,
            FromEmail = config.FromEmail,
            FromName = config.FromName,
            EnableSsl = config.EnableSsl,
            Source = "Database"
        };
    }
}

public interface IEmailDeliveryService
{
    Task SendAsync(string to, string subject, string htmlBody, string? plainText, string? cc = null, string? bcc = null, CancellationToken cancellationToken = default);
}

public class SmtpEmailDeliveryService : IEmailDeliveryService
{
    private readonly IEmailConfigurationResolver _resolver;
    private readonly ILogger<SmtpEmailDeliveryService> _logger;

    public SmtpEmailDeliveryService(IEmailConfigurationResolver resolver, ILogger<SmtpEmailDeliveryService> logger)
    {
        _resolver = resolver;
        _logger = logger;
    }

    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        string? plainText,
        string? cc = null,
        string? bcc = null,
        CancellationToken cancellationToken = default)
    {
        var settings = await _resolver.ResolveAsync(cancellationToken)
            ?? throw new InvalidOperationException("Email is not configured. Set SMTP_* environment variables or an active Email Configuration.");

        using var message = new MailMessage
        {
            From = new MailAddress(settings.FromEmail, settings.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(to);
        if (!string.IsNullOrWhiteSpace(plainText))
        {
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plainText, null, "text/plain"));
        }

        AddAddresses(message.CC, cc);
        AddAddresses(message.Bcc, bcc);

        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = settings.EnableSsl,
            Credentials = new NetworkCredential(settings.Username, settings.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation("SMTP message accepted for delivery to {RecipientCount} recipient(s) via {Source}.", 1, settings.Source);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMTP delivery failed for a queued message.");
            throw;
        }
    }

    private static void AddAddresses(MailAddressCollection collection, string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return;
        }

        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            collection.Add(part);
        }
    }
}

public interface IEmailQueueService
{
    Task<long> EnqueueTemplateAsync(
        string templateKey,
        string toEmail,
        IReadOnlyDictionary<string, string> variables,
        string? relatedUserId = null,
        string? idempotencyKey = null,
        DateTime? scheduledAtUtc = null,
        CancellationToken cancellationToken = default);

    Task<long> EnqueueRawAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? plainTextBody = null,
        string? templateKey = null,
        string? relatedUserId = null,
        string? idempotencyKey = null,
        DateTime? scheduledAtUtc = null,
        CancellationToken cancellationToken = default);

    Task<int> ProcessPendingBatchAsync(int batchSize = 20, CancellationToken cancellationToken = default);
    Task RetryAsync(long queueId, CancellationToken cancellationToken = default);
}

public class EmailQueueService : IEmailQueueService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailDeliveryService _delivery;
    private readonly ILogger<EmailQueueService> _logger;

    public EmailQueueService(ApplicationDbContext db, IEmailDeliveryService delivery, ILogger<EmailQueueService> logger)
    {
        _db = db;
        _delivery = delivery;
        _logger = logger;
    }

    public async Task<long> EnqueueTemplateAsync(
        string templateKey,
        string toEmail,
        IReadOnlyDictionary<string, string> variables,
        string? relatedUserId = null,
        string? idempotencyKey = null,
        DateTime? scheduledAtUtc = null,
        CancellationToken cancellationToken = default)
    {
        var template = await _db.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TemplateKey == templateKey && t.IsActive, cancellationToken)
            ?? throw new InvalidOperationException($"Active email template '{templateKey}' was not found.");

        var rendered = EmailTemplateRenderer.Render(
            template.Subject,
            template.Body,
            template.PlainTextBody,
            variables,
            requireAllVariables: false);

        return await EnqueueRawAsync(
            toEmail,
            rendered.Subject,
            rendered.HtmlBody,
            rendered.PlainTextBody,
            templateKey,
            relatedUserId,
            idempotencyKey,
            scheduledAtUtc,
            cancellationToken);
    }

    public async Task<long> EnqueueRawAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? plainTextBody = null,
        string? templateKey = null,
        string? relatedUserId = null,
        string? idempotencyKey = null,
        DateTime? scheduledAtUtc = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await _db.EmailQueue
                .Where(q => q.IdempotencyKey == idempotencyKey
                    && (q.Status == EmailQueueStatuses.Pending
                        || q.Status == EmailQueueStatuses.Processing
                        || q.Status == EmailQueueStatuses.Sent))
                .Select(q => q.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing > 0)
            {
                return existing;
            }
        }

        var item = new EmailQueueItem
        {
            ToEmail = toEmail.Trim(),
            Subject = subject,
            HtmlBody = EmailTemplateRenderer.SanitizeHtml(htmlBody),
            PlainTextBody = plainTextBody,
            TemplateKey = templateKey,
            RelatedUserId = relatedUserId,
            IdempotencyKey = idempotencyKey,
            Status = EmailQueueStatuses.Pending,
            ScheduledAt = scheduledAtUtc ?? DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        _db.EmailQueue.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
        return item.Id;
    }

    public async Task<int> ProcessPendingBatchAsync(int batchSize = 20, CancellationToken cancellationToken = default)
    {
        await RecoverStuckProcessingAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var candidates = await _db.EmailQueue
            .Where(q => q.Status == EmailQueueStatuses.Pending && q.ScheduledAt <= now)
            .OrderBy(q => q.ScheduledAt)
            .ThenBy(q => q.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var item in candidates)
        {
            // Claim row
            item.Status = EmailQueueStatuses.Processing;
            item.LastAttemptAt = DateTime.UtcNow;
            item.Attempts += 1;
            item.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            try
            {
                await _delivery.SendAsync(
                    item.ToEmail,
                    item.Subject,
                    item.HtmlBody,
                    item.PlainTextBody,
                    item.Cc,
                    item.Bcc,
                    cancellationToken);

                item.Status = EmailQueueStatuses.Sent;
                item.SentAt = DateTime.UtcNow;
                item.ErrorMessage = null;
                item.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                sent++;
            }
            catch (Exception ex)
            {
                var message = ex.Message;
                if (item.Attempts >= item.MaxAttempts)
                {
                    item.Status = EmailQueueStatuses.Failed;
                    item.ErrorMessage = Truncate(message, 1000);
                }
                else
                {
                    var delayMinutes = Math.Pow(2, Math.Min(item.Attempts, 6));
                    item.Status = EmailQueueStatuses.Pending;
                    item.ScheduledAt = DateTime.UtcNow.AddMinutes(delayMinutes);
                    item.ErrorMessage = Truncate(message, 1000);
                }

                item.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                _logger.LogWarning("Email queue item {QueueId} attempt {Attempt} failed.", item.Id, item.Attempts);
            }
        }

        return sent;
    }

    public async Task RetryAsync(long queueId, CancellationToken cancellationToken = default)
    {
        var item = await _db.EmailQueue.FirstOrDefaultAsync(q => q.Id == queueId, cancellationToken)
            ?? throw new InvalidOperationException("Queue item not found.");

        if (item.Status is not (EmailQueueStatuses.Failed or EmailQueueStatuses.Cancelled))
        {
            throw new InvalidOperationException("Only failed or cancelled emails can be retried.");
        }

        item.Status = EmailQueueStatuses.Pending;
        item.ScheduledAt = DateTime.UtcNow;
        item.ErrorMessage = null;
        item.UpdatedAt = DateTime.UtcNow;
        // Keep Attempts so MaxAttempts still bounds total tries; allow one more window by resetting attempts lightly
        item.Attempts = Math.Max(0, item.Attempts - 1);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task RecoverStuckProcessingAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-15);
        var stuck = await _db.EmailQueue
            .Where(q => q.Status == EmailQueueStatuses.Processing && q.LastAttemptAt != null && q.LastAttemptAt < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var item in stuck)
        {
            item.Status = item.Attempts >= item.MaxAttempts ? EmailQueueStatuses.Failed : EmailQueueStatuses.Pending;
            item.UpdatedAt = DateTime.UtcNow;
            if (item.Status == EmailQueueStatuses.Pending)
            {
                item.ScheduledAt = DateTime.UtcNow;
            }
        }

        if (stuck.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];
}

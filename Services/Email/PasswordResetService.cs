using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services.Email;

public interface IPasswordResetService
{
    Task RequestResetAsync(string identifier, string accountRole, string resetBaseUrl, string? clientKey = null, CancellationToken cancellationToken = default);
    Task<(bool Ok, string? Error, ApplicationUser? User)> ValidateTokenAsync(string rawToken, CancellationToken cancellationToken = default);
    Task<(bool Ok, string? Error)> ResetPasswordAsync(string rawToken, string newPassword, CancellationToken cancellationToken = default);
}

public class PasswordResetService : IPasswordResetService
{
    private static readonly ConcurrentDictionary<string, List<DateTime>> RateLimitBuckets = new();
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailQueueService _emailQueue;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IEmailQueueService emailQueue,
        IConfiguration configuration,
        ILogger<PasswordResetService> logger)
    {
        _db = db;
        _userManager = userManager;
        _emailQueue = emailQueue;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task RequestResetAsync(
        string identifier,
        string accountRole,
        string resetBaseUrl,
        string? clientKey = null,
        CancellationToken cancellationToken = default)
    {
        var rateKey = $"{accountRole}:{identifier.Trim().ToLowerInvariant()}:{clientKey ?? "anon"}";
        if (!AllowRequest(rateKey))
        {
            _logger.LogInformation("Password reset rate limit hit for a request.");
            return;
        }

        var user = await FindUserAsync(identifier, accountRole);
        if (user is null)
        {
            return;
        }

        if (string.Equals(accountRole, "Student", StringComparison.OrdinalIgnoreCase))
        {
            var student = await _db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdentityUserId == user.Id, cancellationToken);
            if (student is null || !RecordStatus.IsActive(student.Status))
            {
                return;
            }
        }
        else if (!user.IsEnabled)
        {
            return;
        }

        var toEmail = await ResolveDeliveryEmailAsync(user, accountRole);
        if (string.IsNullOrWhiteSpace(toEmail) || toEmail.EndsWith("@students.local", StringComparison.OrdinalIgnoreCase))
        {
            // No deliverable address — still stay silent to the caller.
            _logger.LogInformation("Password reset skipped because no deliverable email was available for the account.");
            return;
        }

        var previous = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in previous)
        {
            token.UsedAt = DateTime.UtcNow;
        }

        var rawToken = TokenHashing.CreateToken();
        var minutes = int.TryParse(_configuration["PasswordReset:ExpirationMinutes"], out var m) ? m : 45;
        _db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = TokenHashing.Hash(rawToken),
            ExpiresAt = DateTime.UtcNow.AddMinutes(minutes),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        var resetUrl = $"{resetBaseUrl.TrimEnd('/')}?token={Uri.EscapeDataString(rawToken)}";
        var schoolName = _configuration["SMTP_FROM_NAME"]
            ?? _configuration["School:Name"]
            ?? "School Management System";

        await _emailQueue.EnqueueTemplateAsync(
            EmailTemplateKeys.ForgotPassword,
            toEmail,
            new Dictionary<string, string>
            {
                ["UserName"] = user.UserName ?? identifier,
                ["StudentName"] = user.FullName,
                ["ResetUrl"] = resetUrl,
                ["SchoolName"] = schoolName,
                ["ExpirationMinutes"] = minutes.ToString()
            },
            relatedUserId: user.Id,
            idempotencyKey: $"pwdreset:{user.Id}:{DateTime.UtcNow:yyyyMMddHHmm}",
            cancellationToken: cancellationToken);

        _db.EmailAuditLogs.Add(new EmailAuditLog
        {
            Action = "PasswordResetRequested",
            ActorUserId = AuditActorCodes.FromRole(accountRole),
            Details = $"Role={accountRole}",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(bool Ok, string? Error, ApplicationUser? User)> ValidateTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return (false, "Reset link is invalid.", null);
        }

        var hash = TokenHashing.Hash(rawToken);
        var token = await _db.PasswordResetTokens
            .OrderByDescending(t => t.Id)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null)
        {
            return (false, "Reset link is invalid.", null);
        }

        if (token.UsedAt is not null)
        {
            return (false, "This reset link has already been used.", null);
        }

        if (token.ExpiresAt < DateTime.UtcNow)
        {
            return (false, "This reset link has expired.", null);
        }

        var user = await _userManager.FindByIdAsync(token.UserId);
        if (user is null)
        {
            return (false, "Reset link is invalid.", null);
        }

        if (await _userManager.IsInRoleAsync(user, "Student"))
        {
            var student = await _db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdentityUserId == user.Id, cancellationToken);
            if (student is null || !RecordStatus.IsActive(student.Status))
            {
                return (false, "Reset link is invalid.", null);
            }
        }
        else if (!user.IsEnabled)
        {
            return (false, "Reset link is invalid.", null);
        }

        return (true, null, user);
    }

    public async Task<(bool Ok, string? Error)> ResetPasswordAsync(
        string rawToken,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var (ok, error, user) = await ValidateTokenAsync(rawToken, cancellationToken);
        if (!ok || user is null)
        {
            return (false, error);
        }

        var hash = TokenHashing.Hash(rawToken);
        var token = await _db.PasswordResetTokens
            .FirstAsync(t => t.TokenHash == hash && t.UsedAt == null, cancellationToken);

        var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, identityToken, newPassword);
        if (!result.Succeeded)
        {
            return (false, string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        token.UsedAt = DateTime.UtcNow;
        user.MustChangePassword = false;
        user.UpdatedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        // Invalidate other outstanding tokens
        var others = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.UsedAt == null && t.Id != token.Id)
            .ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            other.UsedAt = DateTime.UtcNow;
        }

        var completedRole = await _userManager.IsInRoleAsync(user, "Student") ? "Student" : "Admin";
        _db.EmailAuditLogs.Add(new EmailAuditLog
        {
            Action = "PasswordResetCompleted",
            ActorUserId = AuditActorCodes.FromRole(completedRole),
            Details = "Password changed via reset link",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        var toEmail = await ResolveDeliveryEmailAsync(user,
            await _userManager.IsInRoleAsync(user, "Student") ? "Student" : "Admin");
        if (!string.IsNullOrWhiteSpace(toEmail) && !toEmail.EndsWith("@students.local", StringComparison.OrdinalIgnoreCase))
        {
            await _emailQueue.EnqueueTemplateAsync(
                EmailTemplateKeys.PasswordChanged,
                toEmail,
                new Dictionary<string, string>
                {
                    ["UserName"] = user.UserName ?? "",
                    ["StudentName"] = user.FullName,
                    ["SchoolName"] = _configuration["SMTP_FROM_NAME"] ?? "School Management System",
                    ["ResetUrl"] = "",
                    ["ExpirationMinutes"] = ""
                },
                relatedUserId: user.Id,
                idempotencyKey: $"pwdchanged:{user.Id}:{DateTime.UtcNow:yyyyMMddHHmmss}",
                cancellationToken: cancellationToken);
        }

        return (true, null);
    }

    private async Task<ApplicationUser?> FindUserAsync(string identifier, string accountRole)
    {
        var trimmed = identifier.Trim();
        ApplicationUser? user;
        if (accountRole == "Student")
        {
            user = await _userManager.FindByNameAsync(trimmed);
            if (user is null || !await _userManager.IsInRoleAsync(user, "Student"))
            {
                return null;
            }
        }
        else
        {
            user = await _userManager.FindByEmailAsync(trimmed)
                ?? await _userManager.FindByNameAsync(trimmed);
            if (user is null || !await _userManager.IsInRoleAsync(user, "Admin"))
            {
                return null;
            }
        }

        return user;
    }

    private async Task<string?> ResolveDeliveryEmailAsync(ApplicationUser user, string accountRole)
    {
        if (accountRole == "Student")
        {
            var contact = await _db.Students
                .AsNoTracking()
                .Where(s => s.IdentityUserId == user.Id)
                .Select(s => s.Email)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(contact))
            {
                return contact.Trim();
            }
        }

        return user.Email;
    }

    private static bool AllowRequest(string key)
    {
        var now = DateTime.UtcNow;
        var bucket = RateLimitBuckets.GetOrAdd(key, _ => new List<DateTime>());
        lock (bucket)
        {
            bucket.RemoveAll(t => t < now.AddMinutes(-15));
            if (bucket.Count >= 5)
            {
                return false;
            }

            bucket.Add(now);
            return true;
        }
    }
}

using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;

namespace SchoolManagment.Services.Email;

public static class EmailScheduleCalculator
{
    public static DateTime CalculateNextRunUtc(
        string frequency,
        TimeSpan scheduledTime,
        string timeZoneId,
        DayOfWeek? dayOfWeek,
        int? dayOfMonth,
        DateTime? fromUtc = null)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var from = fromUtc ?? DateTime.UtcNow;
        var localFrom = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(from, DateTimeKind.Utc), tz);

        DateTime localCandidate = frequency switch
        {
            EmailScheduleFrequencies.Weekly => NextWeekly(localFrom, scheduledTime, dayOfWeek ?? DayOfWeek.Monday),
            EmailScheduleFrequencies.Monthly => NextMonthly(localFrom, scheduledTime, dayOfMonth ?? 1),
            _ => NextDaily(localFrom, scheduledTime)
        };

        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localCandidate, DateTimeKind.Unspecified), tz);
    }

    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("UTC");
            }
            catch
            {
                return TimeZoneInfo.Utc;
            }
        }
    }

    private static DateTime NextDaily(DateTime localFrom, TimeSpan time)
    {
        var today = localFrom.Date.Add(time);
        return today > localFrom ? today : today.AddDays(1);
    }

    private static DateTime NextWeekly(DateTime localFrom, TimeSpan time, DayOfWeek day)
    {
        var daysUntil = ((int)day - (int)localFrom.DayOfWeek + 7) % 7;
        var candidate = localFrom.Date.AddDays(daysUntil).Add(time);
        if (candidate <= localFrom)
        {
            candidate = candidate.AddDays(7);
        }

        return candidate;
    }

    private static DateTime NextMonthly(DateTime localFrom, TimeSpan time, int dayOfMonth)
    {
        dayOfMonth = Math.Clamp(dayOfMonth, 1, 28);
        var year = localFrom.Year;
        var month = localFrom.Month;
        var candidate = new DateTime(year, month, dayOfMonth).Add(time);
        if (candidate <= localFrom)
        {
            candidate = candidate.AddMonths(1);
        }

        return candidate;
    }
}

public interface IEmailScheduleService
{
    Task ProcessDueSchedulesAsync(CancellationToken cancellationToken = default);
}

public class EmailScheduleService : IEmailScheduleService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailQueueService _queue;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailScheduleService> _logger;

    public EmailScheduleService(
        ApplicationDbContext db,
        IEmailQueueService queue,
        IConfiguration configuration,
        ILogger<EmailScheduleService> logger)
    {
        _db = db;
        _queue = queue;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task ProcessDueSchedulesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var due = await _db.EmailScheduleSettings
            .Where(s => s.IsEnabled && s.NextRunAt != null && s.NextRunAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var schedule in due)
        {
            try
            {
                var adminEmail = _configuration["ADMIN_EMAIL"]
                    ?? _configuration["Seed:AdminEmail"]
                    ?? "admin@school.com";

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
                    idempotencyKey: $"schedule:{schedule.Id}:{schedule.NextRunAt:yyyyMMddHHmm}",
                    cancellationToken: cancellationToken);

                schedule.LastRunAt = now;
                schedule.NextRunAt = EmailScheduleCalculator.CalculateNextRunUtc(
                    schedule.Frequency,
                    schedule.ScheduledTime,
                    schedule.TimeZone,
                    schedule.DayOfWeek,
                    schedule.DayOfMonth,
                    now.AddSeconds(1));
                schedule.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed processing email schedule {ScheduleId}.", schedule.Id);
            }
        }
    }
}

public class EmailBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailBackgroundWorker> _logger;

    public EmailBackgroundWorker(IServiceScopeFactory scopeFactory, ILogger<EmailBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Email background worker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var queue = scope.ServiceProvider.GetRequiredService<IEmailQueueService>();
                var schedules = scope.ServiceProvider.GetRequiredService<IEmailScheduleService>();
                await schedules.ProcessDueSchedulesAsync(stoppingToken);
                await queue.ProcessPendingBatchAsync(25, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Email background worker iteration failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}

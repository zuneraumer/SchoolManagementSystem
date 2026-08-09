using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services.Email;
using Xunit;

namespace SchoolManagment.Tests;

public class EmailSystemTests
{
    [Fact]
    public void TemplateRenderer_ReplacesVariables_AndStripsScripts()
    {
        var result = EmailTemplateRenderer.Render(
            "Hello {{UserName}}",
            "<p>{{StudentName}}</p><script>alert(1)</script>",
            "Plain {{SchoolName}}",
            new Dictionary<string, string>
            {
                ["UserName"] = "jdoe",
                ["StudentName"] = "Jane",
                ["SchoolName"] = "Demo School"
            });

        Assert.Equal("Hello jdoe", result.Subject);
        Assert.Contains("Jane", result.HtmlBody);
        Assert.DoesNotContain("<script>", result.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Plain Demo School", result.PlainTextBody);
        Assert.Empty(result.MissingVariables);
    }

    [Fact]
    public void TemplateRenderer_TracksMissingVariables()
    {
        var result = EmailTemplateRenderer.Render(
            "Hi {{UserName}}",
            "Reset {{ResetUrl}}",
            null,
            new Dictionary<string, string> { ["UserName"] = "a" });

        Assert.Contains("ResetUrl", result.MissingVariables);
        Assert.Contains("{{ResetUrl}}", result.HtmlBody);
    }

    [Fact]
    public void ScheduleCalculator_Daily_IsTimezoneAware()
    {
        var from = new DateTime(2026, 8, 3, 12, 0, 0, DateTimeKind.Utc);
        var next = EmailScheduleCalculator.CalculateNextRunUtc(
            EmailScheduleFrequencies.Daily,
            new TimeSpan(9, 0, 0),
            "UTC",
            null,
            null,
            from);
        Assert.Equal(new DateTime(2026, 8, 4, 9, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public async Task DefaultTemplates_AreSeeded_OnceWithoutOverwrite()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var db = provider.GetRequiredService<ApplicationDbContext>();

        var count = await db.EmailTemplates.CountAsync();
        Assert.True(count >= 5);

        var forgot = await db.EmailTemplates.SingleAsync(t => t.TemplateKey == EmailTemplateKeys.ForgotPassword);
        forgot.Subject = "Custom subject";
        await db.SaveChangesAsync();

        await DbInitializer.InitializeAsync(provider);
        forgot = await db.EmailTemplates.SingleAsync(t => t.TemplateKey == EmailTemplateKeys.ForgotPassword);
        Assert.Equal("Custom subject", forgot.Subject);
    }

    [Fact]
    public async Task EmailQueue_CreatesPendingItem_WithIdempotency()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var queue = provider.GetRequiredService<IEmailQueueService>();

        var id1 = await queue.EnqueueRawAsync("a@example.com", "Subj", "<p>Hi</p>", idempotencyKey: "k1");
        var id2 = await queue.EnqueueRawAsync("a@example.com", "Subj", "<p>Hi</p>", idempotencyKey: "k1");
        Assert.Equal(id1, id2);

        var db = provider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.EmailQueue.CountAsync(q => q.IdempotencyKey == "k1"));
    }

    [Fact]
    public async Task PasswordReset_StoresHashedToken_AndExpires()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var reset = provider.GetRequiredService<IPasswordResetService>();
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();

        var admin = await users.FindByEmailAsync("admin-email@example.com");
        Assert.NotNull(admin);

        await reset.RequestResetAsync("admin-email@example.com", "Admin", "https://localhost/Account/ResetPassword", "test-ip");

        var tokenRow = await db.PasswordResetTokens.OrderByDescending(t => t.Id).FirstAsync();
        Assert.False(string.IsNullOrWhiteSpace(tokenRow.TokenHash));
        Assert.True(tokenRow.ExpiresAt > DateTime.UtcNow);
        Assert.Null(tokenRow.UsedAt);

        // Raw token is not stored
        Assert.DoesNotContain("=", tokenRow.TokenHash); // hex hash
        var (ok, _, _) = await reset.ValidateTokenAsync("not-a-real-token");
        Assert.False(ok);
    }

    [Fact]
    public async Task PasswordReset_SuccessfulFlow_HashesNewPassword()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync("admin-email@example.com");
        Assert.NotNull(admin);

        var raw = TokenHashing.CreateToken();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = admin!.Id,
            TokenHash = TokenHashing.Hash(raw),
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var reset = provider.GetRequiredService<IPasswordResetService>();
        var (ok, error) = await reset.ResetPasswordAsync(raw, "BrandNew@99");
        Assert.True(ok, error);
        Assert.True(await users.CheckPasswordAsync(admin, "BrandNew@99"));
        Assert.False(await users.CheckPasswordAsync(admin, "AdminPass@123"));

        var used = await db.PasswordResetTokens.SingleAsync(t => t.TokenHash == TokenHashing.Hash(raw));
        Assert.NotNull(used.UsedAt);

        var (ok2, _) = await reset.ResetPasswordAsync(raw, "Another@99");
        Assert.False(ok2);
    }

    [Fact]
    public void SmtpProtector_RoundTripsPassword()
    {
        var provider = DataProtectionProvider.Create("SchoolManagment.Tests");
        var protector = new SmtpCredentialProtector(provider);
        var encrypted = protector.Encrypt("SecretPass@1");
        Assert.NotEqual("SecretPass@1", encrypted);
        Assert.Equal("SecretPass@1", protector.Decrypt(encrypted));
    }

    private static ServiceProvider BuildServices()
    {
        IConfiguration configuration = new TestConfiguration(new[]
        {
            ("ADMIN_EMAIL", "admin-email@example.com"),
            ("ADMIN_PASSWORD", "AdminPass@123")
        });
        var root = new InMemoryDatabaseRoot();
        var name = "email-" + Guid.NewGuid();

        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(name, root));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddScoped<ISmtpCredentialProtector, SmtpCredentialProtector>();
        services.AddScoped<IEmailConfigurationResolver, EmailConfigurationResolver>();
        services.AddScoped<IEmailDeliveryService, NoOpEmailDelivery>();
        services.AddScoped<IEmailQueueService, EmailQueueService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IEmailScheduleService, EmailScheduleService>();
        return services.BuildServiceProvider();
    }

    private sealed class NoOpEmailDelivery : IEmailDeliveryService
    {
        public Task SendAsync(string to, string subject, string htmlBody, string? plainText, string? cc = null, string? bcc = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class TestConfiguration : IConfiguration
    {
        private readonly Dictionary<string, string?> _values;

        public TestConfiguration(IEnumerable<(string Key, string Value)> values)
        {
            _values = values.ToDictionary(x => x.Key, x => (string?)x.Value, StringComparer.OrdinalIgnoreCase);
        }

        public string? this[string key]
        {
            get => _values.TryGetValue(key, out var value) ? value : null;
            set => _values[key] = value;
        }

        public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
        public IConfigurationSection GetSection(string key) => new EmptySection(key);

        private sealed class EmptySection(string path) : IConfigurationSection
        {
            public string? this[string key] { get => null; set { } }
            public string Key => path;
            public string Path => path;
            public string? Value { get; set; }
            public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
            public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
            public IConfigurationSection GetSection(string key) => new EmptySection($"{path}:{key}");
        }
    }
}

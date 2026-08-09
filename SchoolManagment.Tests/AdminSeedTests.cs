using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using SchoolManagment.Data;
using SchoolManagment.Models;
using Xunit;

namespace SchoolManagment.Tests;

public class AdminSeedTests
{
    [Fact]
    public async Task EnsureAdmin_CreatesAdmin_WithHashedPassword_OnlyWhenMissing()
    {
        await using var provider = BuildServices(
            ("ADMIN_EMAIL", "seed-admin@example.com"),
            ("ADMIN_PASSWORD", "SeedPass@123"));

        var configuration = provider.GetRequiredService<IConfiguration>();
        Assert.Equal("seed-admin@example.com", configuration["ADMIN_EMAIL"]);

        await DbInitializer.InitializeAsync(provider);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await userManager.Users.AnyAsync(), "Expected seed to create at least one admin user.");

        var admin = await userManager.FindByEmailAsync("seed-admin@example.com");
        Assert.NotNull(admin);
        Assert.True(await userManager.IsInRoleAsync(admin!, "Admin"));
        Assert.True(await userManager.CheckPasswordAsync(admin!, "SeedPass@123"));
        Assert.False(string.Equals(admin!.PasswordHash, "SeedPass@123", StringComparison.Ordinal));

        var token = await userManager.GeneratePasswordResetTokenAsync(admin);
        await userManager.ResetPasswordAsync(admin, token, "NewPass@456");

        await DbInitializer.InitializeAsync(provider);

        admin = await userManager.FindByEmailAsync("seed-admin@example.com");
        Assert.NotNull(admin);
        Assert.True(await userManager.CheckPasswordAsync(admin!, "NewPass@456"));
        Assert.False(await userManager.CheckPasswordAsync(admin!, "SeedPass@123"));
    }

    [Fact]
    public async Task AdminLogin_ValidPassword_Succeeds_InvalidPassword_Fails()
    {
        await using var provider = BuildServices(
            ("ADMIN_EMAIL", "login-admin@example.com"),
            ("ADMIN_PASSWORD", "ValidPass@123"));

        await DbInitializer.InitializeAsync(provider);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await userManager.FindByEmailAsync("login-admin@example.com");
        Assert.NotNull(admin);

        Assert.True(await userManager.CheckPasswordAsync(admin!, "ValidPass@123"));
        Assert.False(await userManager.CheckPasswordAsync(admin!, "WrongPass@999"));
    }

    private static ServiceProvider BuildServices(params (string Key, string Value)[] config)
    {
        IConfiguration configuration = new TestConfiguration(config);
        var databaseName = "seed-" + Guid.NewGuid();
        var databaseRoot = new InMemoryDatabaseRoot();

        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o =>
            o.UseInMemoryDatabase(databaseName, databaseRoot));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        return services.BuildServiceProvider();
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
            public string? this[string key]
            {
                get => null;
                set { }
            }

            public string Key => path;
            public string Path => path;
            public string? Value { get; set; }
            public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
            public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
            public IConfigurationSection GetSection(string key) => new EmptySection($"{path}:{key}");
        }
    }
}

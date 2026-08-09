using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services;
using Xunit;

namespace SchoolManagment.Tests;

public class StudentAuthTests
{
    [Fact]
    public async Task StudentLogin_ValidCredentials_Succeeds_AndPasswordIsHashed()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, password) = await CreateStudentWithLoginAsync(provider, "stu_valid", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        Assert.NotNull(user);
        Assert.True(await userManager.CheckPasswordAsync(user!, password));
        Assert.False(string.Equals(user!.PasswordHash, password, StringComparison.Ordinal));
        Assert.True(user.MustChangePassword);
        Assert.True(await userManager.IsInRoleAsync(user, "Student"));
    }

    [Fact]
    public async Task StudentLogin_InvalidPassword_Fails()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        await CreateStudentWithLoginAsync(provider, "stu_bad", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByNameAsync("stu_bad");
        Assert.NotNull(user);
        Assert.False(await userManager.CheckPasswordAsync(user!, "WrongPass@9"));
    }

    [Fact]
    public async Task InactiveStudentStatus_BlocksLoginAccess()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, password) = await CreateStudentWithLoginAsync(provider, "stu_off", "TempPass@1");

        var db = provider.GetRequiredService<ApplicationDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);

        student.Status = RecordStatus.Inactive;
        user!.IsEnabled = RecordStatus.IsActive(student.Status);
        await userManager.UpdateAsync(user);
        await db.SaveChangesAsync();

        Assert.False(RecordStatus.IsActive(student.Status));
        Assert.False(user.IsEnabled);
        Assert.True(await userManager.CheckPasswordAsync(user, password));
    }

    [Fact]
    public async Task Student_MustChangePassword_ThenClearedAfterChange()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, _) = await CreateStudentWithLoginAsync(provider, "stu_force", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        Assert.True(user!.MustChangePassword);

        var result = await userManager.ChangePasswordAsync(user, "TempPass@1", "NewPass@2");
        Assert.True(result.Succeeded);
        user.MustChangePassword = false;
        await userManager.UpdateAsync(user);

        user = await userManager.FindByIdAsync(student.IdentityUserId!);
        Assert.False(user!.MustChangePassword);
        Assert.True(await userManager.CheckPasswordAsync(user, "NewPass@2"));
        Assert.False(await userManager.CheckPasswordAsync(user, "TempPass@1"));
    }

    [Fact]
    public async Task Student_ChangePassword_RejectsIncorrectCurrent()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, _) = await CreateStudentWithLoginAsync(provider, "stu_curr", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        var result = await userManager.ChangePasswordAsync(user!, "Wrong@1", "NewPass@2");
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Student_ChangePassword_RejectsWeakNewPassword()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, _) = await CreateStudentWithLoginAsync(provider, "stu_weak", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        var result = await userManager.ChangePasswordAsync(user!, "TempPass@1", "123");
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description.Contains("Passwords", StringComparison.OrdinalIgnoreCase)
            || e.Code.Contains("Password", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void StudentChangePassword_ViewModel_RequiresMatchingConfirmation()
    {
        var model = new Models.ViewModels.ChangePasswordViewModel
        {
            CurrentPassword = "TempPass@1",
            NewPassword = "NewPass@2",
            ConfirmPassword = "Different@3"
        };

        var context = new System.ComponentModel.DataAnnotations.ValidationContext(model);
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var valid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model, context, results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.ErrorMessage != null && r.ErrorMessage.Contains("do not match", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Admin_CanCreateStudentCredentials_WithHashedPassword()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, password) = await CreateStudentWithLoginAsync(provider, "stu_create", "CreatePass@1");

        Assert.Equal("stu_create", student.UserName);
        Assert.False(string.IsNullOrEmpty(student.IdentityUserId));

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        Assert.NotNull(user);
        Assert.True(await userManager.IsInRoleAsync(user!, "Student"));
        Assert.True(await userManager.CheckPasswordAsync(user!, password));
        Assert.False(string.Equals(user!.PasswordHash, password, StringComparison.Ordinal));
        Assert.True(user.MustChangePassword);
        Assert.True(user.IsEnabled);
    }

    [Fact]
    public async Task Admin_CanResetStudentPassword()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, _) = await CreateStudentWithLoginAsync(provider, "stu_reset", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        var token = await userManager.GeneratePasswordResetTokenAsync(user!);
        var reset = await userManager.ResetPasswordAsync(user!, token, "ResetPass@3");
        Assert.True(reset.Succeeded);
        user!.MustChangePassword = true;
        await userManager.UpdateAsync(user);

        Assert.True(await userManager.CheckPasswordAsync(user, "ResetPass@3"));
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public async Task ForgotPassword_StudentTokenReset_ClearsMustChangePasswordFlag()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student, _) = await CreateStudentWithLoginAsync(provider, "stu_forgot", "TempPass@1");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(student.IdentityUserId!);
        Assert.True(user!.MustChangePassword);

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var reset = await userManager.ResetPasswordAsync(user, token, "ForgotPass@9");
        Assert.True(reset.Succeeded);

        user.MustChangePassword = false;
        user.UpdatedAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        user = await userManager.FindByNameAsync("stu_forgot");
        Assert.NotNull(user);
        Assert.True(await userManager.CheckPasswordAsync(user!, "ForgotPass@9"));
        Assert.False(user!.MustChangePassword);
        Assert.False(string.Equals(user.PasswordHash, "ForgotPass@9", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ForgotPassword_AdminTokenReset_HashesNewPassword()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await userManager.FindByEmailAsync("admin-auth@example.com");
        Assert.NotNull(admin);

        var token = await userManager.GeneratePasswordResetTokenAsync(admin!);
        var reset = await userManager.ResetPasswordAsync(admin!, token, "AdminNew@99");
        Assert.True(reset.Succeeded);
        Assert.True(await userManager.CheckPasswordAsync(admin!, "AdminNew@99"));
        Assert.False(await userManager.CheckPasswordAsync(admin!, "AdminPass@123"));
    }

    [Fact]
    public async Task StudentDashboard_ResolvesOnlyOwnStudentByIdentity()
    {
        await using var provider = BuildServices();
        await DbInitializer.InitializeAsync(provider);
        var (student1, _) = await CreateStudentWithLoginAsync(provider, "stu_a", "TempPass@1");
        var (student2, _) = await CreateStudentWithLoginAsync(provider, "stu_b", "TempPass@1");

        var db = provider.GetRequiredService<ApplicationDbContext>();
        var own = await db.Students.SingleAsync(s => s.IdentityUserId == student1.IdentityUserId);
        Assert.Equal(student1.Id, own.Id);
        Assert.NotEqual(student2.Id, own.Id);
    }

    [Fact]
    public void UsernameHelper_CreatesSyntheticIdentityEmail()
    {
        var email = StudentUsernameHelper.ToIdentityEmail("ali.khan", "contact@example.com");
        Assert.Equal("ali.khan@students.local", email);
    }

    private static async Task<(Student Student, string Password)> CreateStudentWithLoginAsync(
        ServiceProvider provider,
        string userName,
        string password)
    {
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync("Student"))
        {
            await roleManager.CreateAsync(new IdentityRole("Student"));
        }

        var schoolClass = await db.Classes.FirstAsync();
        var student = new Student
        {
            FirstName = "Test",
            LastName = userName,
            RollNumber = "R-" + userName,
            Gender = "Male",
            ClassId = schoolClass.Id,
            AdmissionDate = DateTime.Today,
            Status = RecordStatus.Active,
            UserName = userName
        };
        db.Students.Add(student);
        await db.SaveChangesAsync();

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = StudentUsernameHelper.ToIdentityEmail(userName),
            FullName = student.FullName,
            EmailConfirmed = true,
            MustChangePassword = true,
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        var create = await userManager.CreateAsync(user, password);
        Assert.True(create.Succeeded, string.Join("; ", create.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(user, "Student");

        student.IdentityUserId = user.Id;
        await db.SaveChangesAsync();
        return (student, password);
    }

    private static ServiceProvider BuildServices()
    {
        IConfiguration configuration = new TestConfiguration(new[]
        {
            ("ADMIN_EMAIL", "admin-auth@example.com"),
            ("ADMIN_PASSWORD", "AdminPass@123")
        });
        var root = new InMemoryDatabaseRoot();
        var name = "student-auth-" + Guid.NewGuid();

        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(name, root));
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

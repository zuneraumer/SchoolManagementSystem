using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Middleware;
using SchoolManagment.Models;
using SchoolManagment.Services;
using SchoolManagment.Services.Email;
using SchoolManagment.Services.Exam;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' is missing. Set ConnectionStrings__DefaultConnection or update appsettings.json.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 6;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddDataProtection();
builder.Services.AddScoped<ISmtpCredentialProtector, SmtpCredentialProtector>();
builder.Services.AddScoped<IEmailConfigurationResolver, EmailConfigurationResolver>();
builder.Services.AddScoped<IEmailDeliveryService, SmtpEmailDeliveryService>();
builder.Services.AddScoped<IEmailQueueService, EmailQueueService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IEmailScheduleService, EmailScheduleService>();
builder.Services.AddHostedService<EmailBackgroundWorker>();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<IGradeService, GradeService>();
builder.Services.AddScoped<IResultCalculationService, ResultCalculationService>();
builder.Services.AddScoped<IExamAuditService, ExamAuditService>();
builder.Services.AddScoped<ITeacherContextService, TeacherContextService>();
builder.Services.AddScoped<ITeacherAuditService, TeacherAuditService>();
builder.Services.AddScoped<ITeacherFileStorage, TeacherFileStorage>();

builder.Services.AddControllersWithViews();

var app = builder.Build();

try
{
    await DbInitializer.InitializeAsync(app.Services);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    logger.LogCritical(ex, "Application startup failed during database initialization.");
    throw;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ForcePasswordChangeMiddleware>();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();

public partial class Program { }

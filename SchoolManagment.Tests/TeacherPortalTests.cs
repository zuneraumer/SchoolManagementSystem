using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchoolManagment.Data;
using SchoolManagment.Models;
using SchoolManagment.Services;
using Xunit;

namespace SchoolManagment.Tests;

public class TeacherPortalTests
{
    [Fact]
    public async Task TeacherContext_ResolvesAssignmentsAndStudents()
    {
        await using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync("Teacher"))
        {
            await roleManager.CreateAsync(new IdentityRole("Teacher"));
        }

        var schoolClass = new SchoolClass { Name = "Grade 8", Section = "B", Status = RecordStatus.Active, CreatedAt = DateTime.UtcNow };
        var subject = new Subject { Name = "English", Code = "ENG8", Status = RecordStatus.Active, CreatedAt = DateTime.UtcNow, MaxMarks = 100 };
        db.Classes.Add(schoolClass);
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        db.ClassSubjects.Add(new ClassSubject { ClassId = schoolClass.Id, SubjectId = subject.Id });

        var student = new Student
        {
            FirstName = "Sara",
            LastName = "Ali",
            RollNumber = "R-100",
            Gender = "Female",
            ClassId = schoolClass.Id,
            Status = RecordStatus.Active,
            AdmissionDate = DateTime.Today,
            RegisteredAt = DateTime.UtcNow
        };
        db.Students.Add(student);

        var user = new ApplicationUser
        {
            UserName = "t.english",
            Email = TeacherUsernameHelper.ToIdentityEmail("t.english"),
            FullName = "English Teacher",
            EmailConfirmed = true,
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        Assert.True((await userManager.CreateAsync(user, "Teacher@123")).Succeeded);
        await userManager.AddToRoleAsync(user, "Teacher");

        var teacher = new Teacher
        {
            EmployeeCode = "T100",
            FirstName = "English",
            LastName = "Teacher",
            Gender = "Female",
            JoiningDate = DateTime.Today,
            Status = RecordStatus.Active,
            CreatedAt = DateTime.UtcNow,
            UserName = "t.english",
            IdentityUserId = user.Id
        };
        db.Teachers.Add(teacher);
        await db.SaveChangesAsync();

        db.TeacherClassSubjects.Add(new TeacherClassSubject
        {
            TeacherId = teacher.Id,
            ClassId = schoolClass.Id,
            SubjectId = subject.Id,
            AcademicYear = "2026-2027",
            Status = RecordStatus.Active,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var contextService = scope.ServiceProvider.GetRequiredService<ITeacherContextService>();
        var assignments = await contextService.GetActiveAssignmentsAsync(teacher.Id);
        Assert.Single(assignments);
        Assert.Equal("English", assignments[0].Subject!.Name);

        var students = await contextService.QueryAssignedStudents(teacher.Id).ToListAsync();
        Assert.Single(students);
        Assert.Equal("R-100", students[0].RollNumber);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o =>
            o.UseInMemoryDatabase("TeacherPortal_" + Guid.NewGuid()));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddScoped<ITeacherContextService, TeacherContextService>();
        return services.BuildServiceProvider();
    }
}

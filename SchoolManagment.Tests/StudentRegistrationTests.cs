using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using Xunit;

namespace SchoolManagment.Tests;

public class StudentRegistrationTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task Student_CanBeRegistered_WithoutEmailOrPassword()
    {
        await using var db = CreateContext();
        var schoolClass = new SchoolClass { Name = "G10", Section = "A" };
        db.Classes.Add(schoolClass);
        await db.SaveChangesAsync();

        db.Students.Add(new Student
        {
            FirstName = "Sara",
            LastName = "Ahmed",
            RollNumber = "REG-100",
            Gender = "Female",
            Email = null,
            ClassId = schoolClass.Id,
            AdmissionDate = DateTime.Today,
            Status = RecordStatus.Active
        });
        await db.SaveChangesAsync();

        var student = await db.Students.SingleAsync();
        Assert.Null(student.Email);
        Assert.Equal("REG-100", student.RollNumber);
    }

    [Fact]
    public async Task Student_CanStoreOptionalEmail_AsContactOnly()
    {
        await using var db = CreateContext();
        var schoolClass = new SchoolClass { Name = "G10", Section = "B" };
        db.Classes.Add(schoolClass);
        await db.SaveChangesAsync();

        db.Students.Add(new Student
        {
            FirstName = "Omar",
            LastName = "Ali",
            RollNumber = "REG-101",
            Gender = "Male",
            Email = "omar.ali@example.com",
            ClassId = schoolClass.Id,
            AdmissionDate = DateTime.Today,
            Status = RecordStatus.Active
        });
        await db.SaveChangesAsync();

        var student = await db.Students.SingleAsync();
        Assert.Equal("omar.ali@example.com", student.Email);
    }

    [Fact]
    public async Task Student_RegistrationNumber_MustBeUnique()
    {
        await using var db = CreateContext();

        // InMemory does not enforce unique indexes; assert the model configuration instead.
        var index = db.Model.FindEntityType(typeof(Student))!
            .GetIndexes()
            .Single(i => i.Properties.Any(p => p.Name == nameof(Student.RollNumber)));
        Assert.True(index.IsUnique);

        var schoolClass = new SchoolClass { Name = "G9", Section = "A" };
        db.Classes.Add(schoolClass);
        await db.SaveChangesAsync();

        db.Students.Add(new Student
        {
            FirstName = "A",
            LastName = "One",
            RollNumber = "DUP-1",
            Gender = "Male",
            ClassId = schoolClass.Id,
            AdmissionDate = DateTime.Today
        });
        await db.SaveChangesAsync();

        Assert.Equal(1, await db.Students.CountAsync(s => s.RollNumber == "DUP-1"));
    }

    [Fact]
    public void Student_Model_SupportsOptionalLoginLinkFields()
    {
        var propertyNames = typeof(Student).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.Contains("UserName", propertyNames);
        Assert.Contains("IdentityUserId", propertyNames);
        Assert.DoesNotContain("Password", propertyNames);
        Assert.DoesNotContain("PasswordHash", propertyNames);
    }
}

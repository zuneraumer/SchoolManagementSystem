using Microsoft.EntityFrameworkCore;
using SchoolManagment.Data;
using SchoolManagment.Models;
using Xunit;

namespace SchoolManagment.Tests;

public class DomainConstraintTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task ClassSubjects_LinkSubjectToMultipleClasses()
    {
        await using var db = CreateContext();
        var c1 = new SchoolClass { Name = "G9", Section = "A" };
        var c2 = new SchoolClass { Name = "G10", Section = "A" };
        var subject = new Subject { Name = "Math", Code = "M1", MaxMarks = 100 };
        db.Classes.AddRange(c1, c2);
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();

        db.ClassSubjects.AddRange(
            new ClassSubject { ClassId = c1.Id, SubjectId = subject.Id },
            new ClassSubject { ClassId = c2.Id, SubjectId = subject.Id });
        await db.SaveChangesAsync();

        var linked = await db.ClassSubjects.CountAsync(cs => cs.SubjectId == subject.Id);
        Assert.Equal(2, linked);
    }

    [Fact]
    public async Task Marks_UniquePerStudentAndAssessment()
    {
        await using var db = CreateContext();
        var schoolClass = new SchoolClass { Name = "G10", Section = "A" };
        var subject = new Subject { Name = "Science", Code = "S1", MaxMarks = 100 };
        db.Classes.Add(schoolClass);
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();

        db.ClassSubjects.Add(new ClassSubject { ClassId = schoolClass.Id, SubjectId = subject.Id });
        var student = new Student
        {
            FirstName = "Test",
            LastName = "Student",
            RollNumber = "R-1",
            ClassId = schoolClass.Id,
            Gender = "Male",
            AdmissionDate = DateTime.Today
        };
        db.Students.Add(student);
        var assessment = new Assessment
        {
            Name = "Quiz 1",
            AssessmentType = "Quiz",
            ClassId = schoolClass.Id,
            SubjectId = subject.Id,
            MaxMarks = 50,
            AssessmentDate = DateTime.Today
        };
        db.Assessments.Add(assessment);
        await db.SaveChangesAsync();

        db.Marks.Add(new Mark
        {
            StudentId = student.Id,
            SubjectId = subject.Id,
            ClassId = schoolClass.Id,
            AssessmentId = assessment.Id,
            ObtainedMarks = 40,
            Percentage = 80,
            Grade = "A",
            ExamName = assessment.Name,
            ExamDate = assessment.AssessmentDate
        });
        await db.SaveChangesAsync();

        Assert.Equal(1, await db.Marks.CountAsync(m =>
            m.StudentId == student.Id && m.AssessmentId == assessment.Id));
    }
}

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Models;

namespace SchoolManagment.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<ClassSubject> ClassSubjects => Set<ClassSubject>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentSubject> StudentSubjects => Set<StudentSubject>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<TeacherClassSubject> TeacherClassSubjects => Set<TeacherClassSubject>();
    public DbSet<TeacherAttendanceSession> TeacherAttendanceSessions => Set<TeacherAttendanceSession>();
    public DbSet<TeacherAttendanceRecord> TeacherAttendanceRecords => Set<TeacherAttendanceRecord>();
    public DbSet<LessonPlan> LessonPlans => Set<LessonPlan>();
    public DbSet<ClassHomework> ClassHomeworks => Set<ClassHomework>();
    public DbSet<HomeworkSubmission> HomeworkSubmissions => Set<HomeworkSubmission>();
    public DbSet<ClassAssignment> ClassAssignments => Set<ClassAssignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<StudyMaterial> StudyMaterials => Set<StudyMaterial>();
    public DbSet<TeacherAuditLog> TeacherAuditLogs => Set<TeacherAuditLog>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Mark> Marks => Set<Mark>();
    public DbSet<AssessmentType> AssessmentTypes => Set<AssessmentType>();
    public DbSet<GradeRule> GradeRules => Set<GradeRule>();
    public DbSet<QuestionBankItem> QuestionBankItems => Set<QuestionBankItem>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<ExamPaper> ExamPapers => Set<ExamPaper>();
    public DbSet<ExamPaperSection> ExamPaperSections => Set<ExamPaperSection>();
    public DbSet<ExamPaperQuestion> ExamPaperQuestions => Set<ExamPaperQuestion>();
    public DbSet<ExamStatusHistory> ExamStatusHistories => Set<ExamStatusHistory>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<EmailConfiguration> EmailConfigurations => Set<EmailConfiguration>();
    public DbSet<EmailScheduleSetting> EmailScheduleSettings => Set<EmailScheduleSetting>();
    public DbSet<EmailQueueItem> EmailQueue => Set<EmailQueueItem>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<EmailAuditLog> EmailAuditLogs => Set<EmailAuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<IdentityRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<string>>().ToTable("UserTokens");

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.IsEnabled).HasDefaultValue(true);
            entity.Property(u => u.MustChangePassword).HasDefaultValue(false);
        });

        builder.Entity<SchoolClass>(entity =>
        {
            entity.ToTable("Classes");
            entity.HasIndex(c => new { c.Name, c.Section }).IsUnique();
            entity.Property(c => c.Status).HasDefaultValue(RecordStatus.Active);
        });

        builder.Entity<Subject>(entity =>
        {
            entity.ToTable("Subjects");
            entity.HasIndex(s => s.Code).IsUnique().HasFilter("[Code] IS NOT NULL");
            entity.Property(s => s.Status).HasDefaultValue(RecordStatus.Active);
        });

        builder.Entity<ClassSubject>(entity =>
        {
            entity.ToTable("ClassSubjects");
            entity.HasKey(cs => new { cs.ClassId, cs.SubjectId });

            entity.HasOne(cs => cs.Class)
                .WithMany(c => c.ClassSubjects)
                .HasForeignKey(cs => cs.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(cs => cs.Subject)
                .WithMany(s => s.ClassSubjects)
                .HasForeignKey(cs => cs.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Student>(entity =>
        {
            entity.ToTable("Students");
            entity.HasIndex(s => s.RollNumber).IsUnique();
            entity.HasIndex(s => s.UserName)
                .IsUnique()
                .HasFilter("[UserName] IS NOT NULL");
            entity.HasIndex(s => s.IdentityUserId)
                .IsUnique()
                .HasFilter("[IdentityUserId] IS NOT NULL");
            entity.Property(s => s.Status).HasDefaultValue(RecordStatus.Active);
            entity.HasOne(s => s.Class)
                .WithMany(c => c.Students)
                .HasForeignKey(s => s.ClassId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StudentSubject>(entity =>
        {
            entity.ToTable("StudentSubjects");
            entity.HasKey(ss => new { ss.StudentId, ss.SubjectId });

            entity.HasOne(ss => ss.Student)
                .WithMany(s => s.StudentSubjects)
                .HasForeignKey(ss => ss.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ss => ss.Subject)
                .WithMany(s => s.StudentSubjects)
                .HasForeignKey(ss => ss.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Teacher>(entity =>
        {
            entity.ToTable("Teachers");
            entity.HasIndex(t => t.EmployeeCode).IsUnique();
            entity.HasIndex(t => t.UserName)
                .IsUnique()
                .HasFilter("[UserName] IS NOT NULL");
            entity.HasIndex(t => t.IdentityUserId)
                .IsUnique()
                .HasFilter("[IdentityUserId] IS NOT NULL");
            entity.Property(t => t.Status).HasDefaultValue(RecordStatus.Active);
        });

        builder.Entity<TeacherClassSubject>(entity =>
        {
            entity.ToTable("TeacherClassSubjects");
            entity.HasIndex(a => new { a.TeacherId, a.ClassId, a.SubjectId, a.AcademicYear }).IsUnique();
            entity.Property(a => a.Status).HasDefaultValue(RecordStatus.Active);

            entity.HasOne(a => a.Teacher)
                .WithMany(t => t.Assignments)
                .HasForeignKey(a => a.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Class)
                .WithMany()
                .HasForeignKey(a => a.ClassId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Subject)
                .WithMany()
                .HasForeignKey(a => a.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TeacherAttendanceSession>(entity =>
        {
            entity.ToTable("TeacherAttendanceSessions");
            entity.HasIndex(s => new { s.TeacherId, s.AttendanceDate, s.ClassId, s.SubjectId, s.Section })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");
            entity.HasOne(s => s.Teacher).WithMany().HasForeignKey(s => s.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.Class).WithMany().HasForeignKey(s => s.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.Subject).WithMany().HasForeignKey(s => s.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TeacherAttendanceRecord>(entity =>
        {
            entity.ToTable("TeacherAttendanceRecords");
            entity.HasIndex(r => new { r.SessionId, r.StudentId }).IsUnique();
            entity.HasOne(r => r.Session).WithMany(s => s.Records).HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.Student).WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<LessonPlan>(entity =>
        {
            entity.ToTable("LessonPlans");
            entity.HasIndex(l => new { l.TeacherId, l.LessonDate, l.ClassId, l.SubjectId });
            entity.HasOne(l => l.Teacher).WithMany().HasForeignKey(l => l.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(l => l.Class).WithMany().HasForeignKey(l => l.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(l => l.Subject).WithMany().HasForeignKey(l => l.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ClassHomework>(entity =>
        {
            entity.ToTable("ClassHomeworks");
            entity.HasOne(h => h.Teacher).WithMany().HasForeignKey(h => h.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(h => h.Class).WithMany().HasForeignKey(h => h.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(h => h.Subject).WithMany().HasForeignKey(h => h.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<HomeworkSubmission>(entity =>
        {
            entity.ToTable("HomeworkSubmissions");
            entity.HasIndex(s => new { s.HomeworkId, s.StudentId }).IsUnique();
            entity.HasOne(s => s.Homework).WithMany(h => h.Submissions).HasForeignKey(s => s.HomeworkId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ClassAssignment>(entity =>
        {
            entity.ToTable("ClassAssignments");
            entity.HasOne(a => a.Teacher).WithMany().HasForeignKey(a => a.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Class).WithMany().HasForeignKey(a => a.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Subject).WithMany().HasForeignKey(a => a.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AssignmentSubmission>(entity =>
        {
            entity.ToTable("AssignmentSubmissions");
            entity.HasIndex(s => new { s.AssignmentId, s.StudentId }).IsUnique();
            entity.HasOne(s => s.Assignment).WithMany(a => a.Submissions).HasForeignKey(s => s.AssignmentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StudyMaterial>(entity =>
        {
            entity.ToTable("StudyMaterials");
            entity.HasOne(m => m.Teacher).WithMany().HasForeignKey(m => m.TeacherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(m => m.Class).WithMany().HasForeignKey(m => m.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(m => m.Subject).WithMany().HasForeignKey(m => m.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TeacherAuditLog>(entity =>
        {
            entity.ToTable("TeacherAuditLogs");
            entity.HasIndex(a => new { a.EntityType, a.EntityId, a.CreatedAt });
        });

        builder.Entity<AssessmentType>(entity =>
        {
            entity.ToTable("AssessmentTypes");
            entity.HasIndex(t => t.Name).IsUnique();
            entity.Property(t => t.Status).HasDefaultValue(RecordStatus.Active);
        });

        builder.Entity<GradeRule>(entity =>
        {
            entity.ToTable("GradeRules");
            entity.HasIndex(g => g.GradeName).IsUnique();
            entity.Property(g => g.IsActive).HasDefaultValue(true);
        });

        builder.Entity<Assessment>(entity =>
        {
            entity.ToTable("Assessments");
            entity.Property(a => a.Status).HasDefaultValue(RecordStatus.Active);
            entity.Property(a => a.MarksWorkflowStatus).HasDefaultValue(ExamWorkflowStatuses.Draft);
            entity.Property(a => a.IncludedInFinalResult).HasDefaultValue(true);

            entity.HasOne(a => a.AssessmentTypeRef)
                .WithMany(t => t.Assessments)
                .HasForeignKey(a => a.AssessmentTypeId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(a => a.Class)
                .WithMany(c => c.Assessments)
                .HasForeignKey(a => a.ClassId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Subject)
                .WithMany(s => s.Assessments)
                .HasForeignKey(a => a.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => new { a.ClassId, a.SubjectId, a.Name }).IsUnique();
        });

        builder.Entity<Mark>(entity =>
        {
            entity.ToTable("Marks");
            entity.HasIndex(m => new { m.StudentId, m.AssessmentId }).IsUnique();
            entity.Property(m => m.WorkflowStatus).HasDefaultValue(ExamWorkflowStatuses.Draft);

            entity.HasOne(m => m.Student)
                .WithMany(s => s.Marks)
                .HasForeignKey(m => m.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Subject)
                .WithMany(s => s.Marks)
                .HasForeignKey(m => m.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.Class)
                .WithMany(c => c.Marks)
                .HasForeignKey(m => m.ClassId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.Assessment)
                .WithMany(a => a.Marks)
                .HasForeignKey(m => m.AssessmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<QuestionBankItem>(entity =>
        {
            entity.ToTable("QuestionBankItems");
            entity.HasOne(q => q.Class).WithMany().HasForeignKey(q => q.ClassId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(q => q.Subject).WithMany().HasForeignKey(q => q.SubjectId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(q => new { q.SubjectId, q.QuestionType, q.IsArchived });
        });

        builder.Entity<QuestionOption>(entity =>
        {
            entity.ToTable("QuestionOptions");
            entity.HasOne(o => o.Question)
                .WithMany(q => q.Options)
                .HasForeignKey(o => o.QuestionBankItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExamPaper>(entity =>
        {
            entity.ToTable("ExamPapers");
            entity.Property(p => p.Status).HasDefaultValue(ExamWorkflowStatuses.Draft);
            entity.HasIndex(p => p.PaperCode);
            entity.HasOne(p => p.AssessmentType).WithMany().HasForeignKey(p => p.AssessmentTypeId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(p => p.Class).WithMany().HasForeignKey(p => p.ClassId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(p => p.Subject).WithMany().HasForeignKey(p => p.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ExamPaperSection>(entity =>
        {
            entity.ToTable("ExamPaperSections");
            entity.HasOne(s => s.Paper)
                .WithMany(p => p.Sections)
                .HasForeignKey(s => s.ExamPaperId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExamPaperQuestion>(entity =>
        {
            entity.ToTable("ExamPaperQuestions");
            entity.Property(q => q.OptionDisplayType).HasMaxLength(20);
            entity.Property(q => q.OptionAlignment).HasMaxLength(20);
            entity.HasOne(q => q.Section)
                .WithMany(s => s.Questions)
                .HasForeignKey(q => q.ExamPaperSectionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(q => q.BankItem)
                .WithMany()
                .HasForeignKey(q => q.QuestionBankItemId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ExamStatusHistory>(entity =>
        {
            entity.ToTable("ExamStatusHistories");
            entity.HasIndex(h => new { h.EntityType, h.EntityId, h.CreatedAt });
        });

        builder.Entity<EmailTemplate>(entity =>
        {
            entity.ToTable("EmailTemplates");
            entity.HasIndex(t => t.TemplateKey).IsUnique();
            entity.Property(t => t.TemplateKey).HasMaxLength(100).IsRequired();
            entity.Property(t => t.TemplateName).HasMaxLength(200).IsRequired();
            entity.Property(t => t.Subject).HasMaxLength(300).IsRequired();
            entity.Property(t => t.AvailableVariables).HasMaxLength(1000);
            entity.Property(t => t.IsActive).HasDefaultValue(true);
        });

        builder.Entity<EmailConfiguration>(entity =>
        {
            entity.ToTable("EmailConfigurations");
            entity.Property(c => c.SmtpHost).HasMaxLength(200).IsRequired();
            entity.Property(c => c.Username).HasMaxLength(200).IsRequired();
            entity.Property(c => c.EncryptedPassword).IsRequired();
            entity.Property(c => c.FromEmail).HasMaxLength(200).IsRequired();
            entity.Property(c => c.FromName).HasMaxLength(200).IsRequired();
            entity.HasIndex(c => c.IsActive);
        });

        builder.Entity<EmailScheduleSetting>(entity =>
        {
            entity.ToTable("EmailScheduleSettings");
            entity.Property(s => s.TemplateKey).HasMaxLength(100).IsRequired();
            entity.Property(s => s.ScheduleName).HasMaxLength(200).IsRequired();
            entity.Property(s => s.Frequency).HasMaxLength(20).IsRequired();
            entity.Property(s => s.TimeZone).HasMaxLength(100).IsRequired();
        });

        builder.Entity<EmailQueueItem>(entity =>
        {
            entity.ToTable("EmailQueue");
            entity.Property(q => q.ToEmail).HasMaxLength(256).IsRequired();
            entity.Property(q => q.Subject).HasMaxLength(300).IsRequired();
            entity.Property(q => q.Status).HasMaxLength(20).IsRequired();
            entity.Property(q => q.TemplateKey).HasMaxLength(100);
            entity.Property(q => q.RelatedUserId).HasMaxLength(450);
            entity.Property(q => q.IdempotencyKey).HasMaxLength(200);
            entity.Property(q => q.ErrorMessage).HasMaxLength(1000);
            entity.HasIndex(q => new { q.Status, q.ScheduledAt });
            entity.HasIndex(q => q.IdempotencyKey);
        });

        builder.Entity<PasswordResetToken>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.Property(t => t.UserId).HasMaxLength(450).IsRequired();
            entity.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(t => t.TokenHash);
            entity.HasIndex(t => new { t.UserId, t.UsedAt });
        });

        builder.Entity<EmailAuditLog>(entity =>
        {
            entity.ToTable("EmailAuditLogs");
            entity.Property(a => a.Action).HasMaxLength(100).IsRequired();
            entity.Property(a => a.ActorUserId).HasMaxLength(450);
            entity.Property(a => a.Details).HasMaxLength(1000);
        });
    }
}

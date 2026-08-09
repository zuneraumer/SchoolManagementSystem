using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchoolManagment.Models;
using SchoolManagment.Services;

namespace SchoolManagment.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        try
        {
            if (context.Database.IsRelational())
            {
                // Only wipe for the ancient ClassId-on-Subjects schema — never for removing student login columns,
                // and never wipe a normal Identity database (AspNetUsers is expected).
                if (await context.Database.CanConnectAsync().ConfigureAwait(false)
                    && await NeedsLegacySchemaResetAsync(context).ConfigureAwait(false))
                {
                    await context.Database.EnsureDeletedAsync().ConfigureAwait(false);
                }

                // Remove orphaned Teachers migration history if the source file was replaced.
                if (await context.Database.CanConnectAsync().ConfigureAwait(false))
                {
                    await context.Database.ExecuteSqlRawAsync(
                        "IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL " +
                        "DELETE FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20260809103246_AddTeachers';")
                        .ConfigureAwait(false);
                }

                await context.Database.MigrateAsync().ConfigureAwait(false);
            }
            else
            {
                await context.Database.EnsureCreatedAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Database migration failed. Check connection string and SQL Server.");
            throw;
        }

        const string adminRole = "Admin";
        if (!await roleManager.RoleExistsAsync(adminRole))
        {
            await roleManager.CreateAsync(new IdentityRole(adminRole));
        }

        const string studentRole = "Student";
        if (!await roleManager.RoleExistsAsync(studentRole))
        {
            await roleManager.CreateAsync(new IdentityRole(studentRole));
        }

        const string teacherRole = "Teacher";
        if (!await roleManager.RoleExistsAsync(teacherRole))
        {
            await roleManager.CreateAsync(new IdentityRole(teacherRole));
        }

        await EnsureAdminAsync(userManager, configuration, logger).ConfigureAwait(false);
        await EnsureDefaultEmailTemplatesAsync(context, logger).ConfigureAwait(false);
        await EnsureExamModuleSeedAsync(context, logger).ConfigureAwait(false);

        if (!await context.Classes.AnyAsync())
        {
            var grade10 = new SchoolClass
            {
                Name = "Grade 10",
                Section = "A",
                Description = "Sample class",
                Status = RecordStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            var math = new Subject
            {
                Name = "Mathematics",
                Code = "MATH10",
                Description = "Core mathematics",
                MaxMarks = 100,
                Status = RecordStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            var science = new Subject
            {
                Name = "Science",
                Code = "SCI10",
                Description = "General science",
                MaxMarks = 100,
                Status = RecordStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            context.Classes.Add(grade10);
            context.Subjects.AddRange(math, science);
            await context.SaveChangesAsync();

            context.ClassSubjects.AddRange(
                new ClassSubject { ClassId = grade10.Id, SubjectId = math.Id },
                new ClassSubject { ClassId = grade10.Id, SubjectId = science.Id });

            var student = new Student
            {
                FirstName = "Ali",
                LastName = "Khan",
                RollNumber = "REG-001",
                Gender = "Male",
                Email = null,
                Phone = "03001234567",
                ClassId = grade10.Id,
                AdmissionDate = DateTime.Today,
                Status = RecordStatus.Active,
                RegisteredAt = DateTime.UtcNow
            };
            student.StudentSubjects.Add(new StudentSubject { SubjectId = math.Id });
            student.StudentSubjects.Add(new StudentSubject { SubjectId = science.Id });
            context.Students.Add(student);

            context.Assessments.Add(new Assessment
            {
                Name = "Midterm Exam",
                AssessmentType = "Exam",
                ClassId = grade10.Id,
                SubjectId = math.Id,
                MaxMarks = 100,
                AssessmentDate = DateTime.Today,
                Status = RecordStatus.Active,
                CreatedAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
        }

        await EnsureDemoTeacherAsync(context, userManager, logger).ConfigureAwait(false);
    }

    private static async Task EnsureDemoTeacherAsync(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger logger)
    {
        const string userName = "teacher";
        const string password = "Teacher@123";
        const string employeeCode = "T001";

        var existingUser = await userManager.FindByNameAsync(userName).ConfigureAwait(false);
        ApplicationUser user;
        if (existingUser is null)
        {
            user = new ApplicationUser
            {
                UserName = userName,
                Email = TeacherUsernameHelper.ToIdentityEmail(userName),
                FullName = "Demo Teacher",
                EmailConfirmed = true,
                MustChangePassword = false,
                IsEnabled = true,
                CreatedAt = DateTime.UtcNow
            };
            var create = await userManager.CreateAsync(user, password).ConfigureAwait(false);
            if (!create.Succeeded)
            {
                logger.LogWarning("Could not create demo teacher login: {Errors}",
                    string.Join("; ", create.Errors.Select(e => e.Description)));
                return;
            }
        }
        else
        {
            user = existingUser;
            user.IsEnabled = true;
            user.MustChangePassword = false;
            await userManager.UpdateAsync(user).ConfigureAwait(false);

            // Ensure known demo password works even if an older orphan user existed.
            var token = await userManager.GeneratePasswordResetTokenAsync(user).ConfigureAwait(false);
            await userManager.ResetPasswordAsync(user, token, password).ConfigureAwait(false);
        }

        if (!await userManager.IsInRoleAsync(user, "Teacher").ConfigureAwait(false))
        {
            await userManager.AddToRoleAsync(user, "Teacher").ConfigureAwait(false);
        }

        var teacher = await context.Teachers
            .FirstOrDefaultAsync(t => t.EmployeeCode == employeeCode || t.IdentityUserId == user.Id || t.UserName == userName)
            .ConfigureAwait(false);

        if (teacher is null)
        {
            teacher = new Teacher
            {
                EmployeeCode = employeeCode,
                FirstName = "Demo",
                LastName = "Teacher",
                Gender = "Male",
                Email = "teacher@school.com",
                Phone = "03007654321",
                Department = "Academics",
                Designation = "Subject Teacher",
                JoiningDate = DateTime.Today,
                Status = RecordStatus.Active,
                CreatedAt = DateTime.UtcNow,
                UserName = userName,
                IdentityUserId = user.Id
            };
            context.Teachers.Add(teacher);
        }
        else
        {
            teacher.Status = RecordStatus.Active;
            teacher.UserName = userName;
            teacher.IdentityUserId = user.Id;
            teacher.Department ??= "Academics";
            teacher.Designation ??= "Subject Teacher";
            teacher.UpdatedAt = DateTime.UtcNow;
        }

        await context.SaveChangesAsync().ConfigureAwait(false);

        var schoolClass = await context.Classes.AsNoTracking()
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);
        var subject = await context.Subjects.AsNoTracking()
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        if (schoolClass is not null && subject is not null)
        {
            var year = $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}";
            var hasAssignment = await context.TeacherClassSubjects
                .AnyAsync(a => a.TeacherId == teacher.Id && a.ClassId == schoolClass.Id && a.SubjectId == subject.Id)
                .ConfigureAwait(false);
            if (!hasAssignment)
            {
                context.TeacherClassSubjects.Add(new TeacherClassSubject
                {
                    TeacherId = teacher.Id,
                    ClassId = schoolClass.Id,
                    SubjectId = subject.Id,
                    AcademicYear = year,
                    Room = "R-101",
                    PeriodsPerWeek = 5,
                    Status = RecordStatus.Active,
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        logger.LogInformation("Ensured demo teacher login: {UserName} / {Password}", userName, password);
    }

    private static async Task EnsureAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var adminEmail = configuration["ADMIN_EMAIL"]
            ?? configuration["Seed:AdminEmail"]
            ?? "admin@school.com";

        var existing = await userManager.FindByEmailAsync(adminEmail);
        if (existing is not null)
        {
            // Never overwrite an existing admin password on startup.
            if (!await userManager.IsInRoleAsync(existing, "Admin"))
            {
                await userManager.AddToRoleAsync(existing, "Admin");
            }

            return;
        }

        var adminPassword = configuration["ADMIN_PASSWORD"]
            ?? configuration["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning(
                "No admin user exists and ADMIN_PASSWORD is not set. Create an admin via Signup or set ADMIN_EMAIL / ADMIN_PASSWORD.");
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FullName = configuration["ADMIN_FULL_NAME"] ?? "Administrator",
            EmailConfirmed = true,
            IsEnabled = true,
            MustChangePassword = false,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(admin, adminPassword);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, "Admin");
            logger.LogInformation("Seeded initial admin account for {Email}.", adminEmail);
        }
        else
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            logger.LogError("Failed to seed admin account: {Errors}", errors);
            throw new InvalidOperationException($"Failed to seed admin account: {errors}");
        }
    }

    private static async Task EnsureDefaultEmailTemplatesAsync(ApplicationDbContext context, ILogger logger)
    {
        var defaults = new[]
        {
            new EmailTemplate
            {
                TemplateKey = EmailTemplateKeys.ForgotPassword,
                TemplateName = "Forgot Password",
                Subject = "Reset your {{SchoolName}} password",
                Body = "<p>Hello {{UserName}},</p><p>Use this link to reset your password (expires in {{ExpirationMinutes}} minutes):</p><p><a href=\"{{ResetUrl}}\">{{ResetUrl}}</a></p><p>{{SchoolName}}</p>",
                PlainTextBody = "Hello {{UserName}}, reset your password: {{ResetUrl}} (expires in {{ExpirationMinutes}} minutes). — {{SchoolName}}",
                AvailableVariables = "UserName,StudentName,ResetUrl,SchoolName,ExpirationMinutes",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                TemplateKey = EmailTemplateKeys.StudentAccountCreated,
                TemplateName = "Student Account Created",
                Subject = "Your {{SchoolName}} student account",
                Body = "<p>Hello {{StudentName}},</p><p>Your student account username is <strong>{{UserName}}</strong>.</p><p>Please sign in and change your temporary password.</p><p>{{SchoolName}}</p>",
                PlainTextBody = "Hello {{StudentName}}, username: {{UserName}}. Sign in and change your temporary password. — {{SchoolName}}",
                AvailableVariables = "UserName,StudentName,SchoolName",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                TemplateKey = EmailTemplateKeys.PasswordChanged,
                TemplateName = "Password Changed",
                Subject = "Your {{SchoolName}} password was changed",
                Body = "<p>Hello {{UserName}},</p><p>Your password was changed successfully. If you did not request this, contact an administrator.</p><p>{{SchoolName}}</p>",
                PlainTextBody = "Hello {{UserName}}, your password was changed. — {{SchoolName}}",
                AvailableVariables = "UserName,StudentName,SchoolName",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                TemplateKey = EmailTemplateKeys.MarksPublished,
                TemplateName = "Marks Published",
                Subject = "New marks available — {{SchoolName}}",
                Body = "<p>Hello {{StudentName}},</p><p>New assessment marks have been published. Sign in to view your results.</p><p>{{SchoolName}}</p>",
                PlainTextBody = "Hello {{StudentName}}, new marks are available. — {{SchoolName}}",
                AvailableVariables = "UserName,StudentName,SchoolName",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new EmailTemplate
            {
                TemplateKey = EmailTemplateKeys.GeneralNotification,
                TemplateName = "General Notification",
                Subject = "{{SchoolName}} notification",
                Body = "<p>Hello {{UserName}},</p><p>This is a notification from {{SchoolName}}.</p>",
                PlainTextBody = "Hello {{UserName}}, notification from {{SchoolName}}.",
                AvailableVariables = "UserName,StudentName,SchoolName,ResetUrl,ExpirationMinutes",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            }
        };

        foreach (var template in defaults)
        {
            var exists = await context.EmailTemplates.AnyAsync(t => t.TemplateKey == template.TemplateKey);
            if (exists)
            {
                continue;
            }

            context.EmailTemplates.Add(template);
            logger.LogInformation("Seeded email template {TemplateKey}.", template.TemplateKey);
        }

        await context.SaveChangesAsync();
    }

    private static async Task EnsureExamModuleSeedAsync(ApplicationDbContext context, ILogger logger)
    {
        if (!await context.AssessmentTypes.AnyAsync())
        {
            var types = new (string Name, string Category, decimal Max, decimal Pass, decimal Weight, int Order)[]
            {
                ("Quiz", "Formative", 20, 8, 10, 1),
                ("Assignment", "Formative", 20, 8, 10, 2),
                ("Homework", "Formative", 10, 4, 0, 3),
                ("Class Test", "Formative", 25, 10, 0, 4),
                ("Monthly Test", "Summative", 50, 20, 0, 5),
                ("Midterm Examination", "Summative", 100, 40, 30, 6),
                ("Final Examination", "Summative", 100, 40, 50, 7),
                ("Practical Examination", "Summative", 50, 20, 0, 8),
                ("Oral Examination", "Summative", 25, 10, 0, 9),
                ("Project", "Formative", 50, 20, 0, 10),
                ("Presentation", "Formative", 20, 8, 0, 11),
                ("Participation", "Formative", 10, 4, 0, 12)
            };

            foreach (var t in types)
            {
                context.AssessmentTypes.Add(new AssessmentType
                {
                    Name = t.Name,
                    Category = t.Category,
                    DefaultMaxMarks = t.Max,
                    DefaultPassingMarks = t.Pass,
                    DefaultWeightage = t.Weight,
                    IncludedInFinalResult = t.Weight > 0 || t.Category == "Summative",
                    DisplayOrder = t.Order,
                    Status = RecordStatus.Active,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await context.SaveChangesAsync();
            logger.LogInformation("Seeded default assessment types.");
        }

        if (!await context.GradeRules.AnyAsync())
        {
            context.GradeRules.AddRange(
                new GradeRule { GradeName = "A+", MinPercentage = 90, MaxPercentage = 100, GradePoint = 4.0m, ResultStatus = "Pass", DisplayOrder = 1, BadgeColor = "#0d6efd" },
                new GradeRule { GradeName = "A", MinPercentage = 80, MaxPercentage = 89.99m, GradePoint = 3.7m, ResultStatus = "Pass", DisplayOrder = 2, BadgeColor = "#198754" },
                new GradeRule { GradeName = "B", MinPercentage = 70, MaxPercentage = 79.99m, GradePoint = 3.0m, ResultStatus = "Pass", DisplayOrder = 3, BadgeColor = "#20c997" },
                new GradeRule { GradeName = "C", MinPercentage = 60, MaxPercentage = 69.99m, GradePoint = 2.0m, ResultStatus = "Pass", DisplayOrder = 4, BadgeColor = "#ffc107" },
                new GradeRule { GradeName = "D", MinPercentage = 50, MaxPercentage = 59.99m, GradePoint = 1.0m, ResultStatus = "Pass", DisplayOrder = 5, BadgeColor = "#fd7e14" },
                new GradeRule { GradeName = "F", MinPercentage = 0, MaxPercentage = 49.99m, GradePoint = 0, ResultStatus = "Fail", DisplayOrder = 6, BadgeColor = "#dc3545" });
            await context.SaveChangesAsync();
            logger.LogInformation("Seeded default grade rules.");
        }

        // Preserve student visibility for assessments that already had marks before the publish workflow.
        var legacy = await context.Assessments
            .Where(a => a.MarksWorkflowStatus == ExamWorkflowStatuses.Draft
                        && context.Marks.Any(m => m.AssessmentId == a.Id)
                        && a.ResultPublicationDate == null)
            .ToListAsync();

        if (legacy.Count > 0)
        {
            foreach (var assessment in legacy)
            {
                assessment.MarksWorkflowStatus = ExamWorkflowStatuses.Published;
                assessment.ResultPublicationDate = DateTime.Today;
                assessment.UpdatedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync();
            logger.LogInformation("Published {Count} legacy assessments that already had marks.", legacy.Count);
        }
    }

    private static async Task<bool> NeedsLegacySchemaResetAsync(ApplicationDbContext context)
    {
        if (!await TableExistsAsync(context, "Classes"))
        {
            return false;
        }

        // Ancient schema: Subjects had ClassId and ClassSubjects did not exist.
        return !await TableExistsAsync(context, "ClassSubjects")
            || !await TableExistsAsync(context, "Assessments");
    }

    private static async Task<bool> TableExistsAsync(ApplicationDbContext context, string tableName)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = @"
SELECT CASE WHEN EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
    WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @tableName
) THEN 1 ELSE 0 END";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@tableName";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);

        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await command.Connection.OpenAsync();
        }

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result) == 1;
    }
}

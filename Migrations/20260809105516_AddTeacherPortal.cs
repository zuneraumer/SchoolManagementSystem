using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManagment.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherPortal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Idempotent: an earlier orphaned AddTeachers migration may already have created this table.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Teachers]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Teachers] (
        [Id] int NOT NULL IDENTITY,
        [EmployeeCode] nvarchar(30) NOT NULL,
        [FirstName] nvarchar(50) NOT NULL,
        [LastName] nvarchar(50) NOT NULL,
        [Gender] nvarchar(20) NOT NULL,
        [Email] nvarchar(100) NULL,
        [Phone] nvarchar(20) NULL,
        [Address] nvarchar(250) NULL,
        [Department] nvarchar(100) NULL,
        [Designation] nvarchar(100) NULL,
        [JoiningDate] datetime2 NOT NULL,
        [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_Teachers_Status] DEFAULT N'Active',
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [UserName] nvarchar(100) NULL,
        [IdentityUserId] nvarchar(450) NULL,
        CONSTRAINT [PK_Teachers] PRIMARY KEY ([Id])
    );
    CREATE UNIQUE INDEX [IX_Teachers_EmployeeCode] ON [dbo].[Teachers] ([EmployeeCode]);
    CREATE UNIQUE INDEX [IX_Teachers_IdentityUserId] ON [dbo].[Teachers] ([IdentityUserId]) WHERE [IdentityUserId] IS NOT NULL;
    CREATE UNIQUE INDEX [IX_Teachers_UserName] ON [dbo].[Teachers] ([UserName]) WHERE [UserName] IS NOT NULL;
END
");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[TeacherClassSubjects]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TeacherClassSubjects] (
        [Id] int NOT NULL IDENTITY,
        [TeacherId] int NOT NULL,
        [ClassId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [AcademicYear] nvarchar(20) NOT NULL,
        [Room] nvarchar(50) NULL,
        [PeriodsPerWeek] int NULL,
        [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_TeacherClassSubjects_Status] DEFAULT N'Active',
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_TeacherClassSubjects] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TeacherClassSubjects_Classes_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [dbo].[Classes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TeacherClassSubjects_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [dbo].[Subjects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TeacherClassSubjects_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [dbo].[Teachers] ([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_TeacherClassSubjects_ClassId] ON [dbo].[TeacherClassSubjects] ([ClassId]);
    CREATE INDEX [IX_TeacherClassSubjects_SubjectId] ON [dbo].[TeacherClassSubjects] ([SubjectId]);
    CREATE UNIQUE INDEX [IX_TeacherClassSubjects_TeacherId_ClassId_SubjectId_AcademicYear]
        ON [dbo].[TeacherClassSubjects] ([TeacherId], [ClassId], [SubjectId], [AcademicYear]);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[TeacherClassSubjects]', N'U') IS NOT NULL
    DROP TABLE [dbo].[TeacherClassSubjects];
IF OBJECT_ID(N'[dbo].[Teachers]', N'U') IS NOT NULL
    DROP TABLE [dbo].[Teachers];
");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManagment.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentLoginCredentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'CreatedAt') IS NULL
    ALTER TABLE [dbo].[Users] ADD [CreatedAt] datetime2 NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME());
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'IsEnabled') IS NULL
    ALTER TABLE [dbo].[Users] ADD [IsEnabled] bit NOT NULL CONSTRAINT DF_Users_IsEnabled DEFAULT (1);
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'LastLoginAt') IS NULL
    ALTER TABLE [dbo].[Users] ADD [LastLoginAt] datetime2 NULL;
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'MustChangePassword') IS NULL
    ALTER TABLE [dbo].[Users] ADD [MustChangePassword] bit NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT (0);
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'UpdatedAt') IS NULL
    ALTER TABLE [dbo].[Users] ADD [UpdatedAt] datetime2 NULL;
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'IdentityUserId') IS NULL
    ALTER TABLE [dbo].[Students] ADD [IdentityUserId] nvarchar(450) NULL;
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'UserName') IS NULL
    ALTER TABLE [dbo].[Students] ADD [UserName] nvarchar(100) NULL;
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'IdentityUserId') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_IdentityUserId' AND object_id = OBJECT_ID(N'dbo.Students'))
    CREATE UNIQUE INDEX [IX_Students_IdentityUserId] ON [dbo].[Students]([IdentityUserId])
    WHERE [IdentityUserId] IS NOT NULL;
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'UserName') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_UserName' AND object_id = OBJECT_ID(N'dbo.Students'))
    CREATE UNIQUE INDEX [IX_Students_UserName] ON [dbo].[Students]([UserName])
    WHERE [UserName] IS NOT NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_IdentityUserId' AND object_id = OBJECT_ID(N'dbo.Students'))
    DROP INDEX [IX_Students_IdentityUserId] ON [dbo].[Students];
");

            migrationBuilder.Sql(@"
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_UserName' AND object_id = OBJECT_ID(N'dbo.Students'))
    DROP INDEX [IX_Students_UserName] ON [dbo].[Students];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'IdentityUserId') IS NOT NULL
    ALTER TABLE [dbo].[Students] DROP COLUMN [IdentityUserId];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Students', 'UserName') IS NOT NULL
    ALTER TABLE [dbo].[Students] DROP COLUMN [UserName];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'CreatedAt') IS NOT NULL
    ALTER TABLE [dbo].[Users] DROP COLUMN [CreatedAt];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'IsEnabled') IS NOT NULL
    ALTER TABLE [dbo].[Users] DROP COLUMN [IsEnabled];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'LastLoginAt') IS NOT NULL
    ALTER TABLE [dbo].[Users] DROP COLUMN [LastLoginAt];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'MustChangePassword') IS NOT NULL
    ALTER TABLE [dbo].[Users] DROP COLUMN [MustChangePassword];
");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.Users', 'UpdatedAt') IS NOT NULL
    ALTER TABLE [dbo].[Users] DROP COLUMN [UpdatedAt];
");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManagment.Migrations
{
    /// <inheritdoc />
    public partial class RemoveStudentAuthentication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Idempotent: safe if columns/indexes were already removed; does not delete student rows.
            migrationBuilder.Sql(@"
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_IdentityUserId' AND object_id = OBJECT_ID(N'dbo.Students'))
    DROP INDEX [IX_Students_IdentityUserId] ON [dbo].[Students];

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Students_UserName' AND object_id = OBJECT_ID(N'dbo.Students'))
    DROP INDEX [IX_Students_UserName] ON [dbo].[Students];

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE Name = N'IdentityUserId' AND Object_ID = OBJECT_ID(N'dbo.Students'))
    ALTER TABLE [dbo].[Students] DROP COLUMN [IdentityUserId];

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE Name = N'UserName' AND Object_ID = OBJECT_ID(N'dbo.Students'))
    ALTER TABLE [dbo].[Students] DROP COLUMN [UserName];
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentityUserId",
                table: "Students",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserName",
                table: "Students",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_IdentityUserId",
                table: "Students",
                column: "IdentityUserId",
                unique: true,
                filter: "[IdentityUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Students_UserName",
                table: "Students",
                column: "UserName",
                unique: true,
                filter: "[UserName] IS NOT NULL");
        }
    }
}

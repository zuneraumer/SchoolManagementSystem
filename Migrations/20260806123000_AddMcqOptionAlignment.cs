using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolManagment.Data;

#nullable disable

namespace SchoolManagment.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260806123000_AddMcqOptionAlignment")]
    public partial class AddMcqOptionAlignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OptionAlignment",
                table: "ExamPaperQuestions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OptionAlignment",
                table: "ExamPaperQuestions");
        }
    }
}

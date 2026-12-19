using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRPV1.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddResearchEventFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AssistanceUsed",
                table: "ResearchEvents",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ElapsedMs",
                table: "ResearchEvents",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ErrorCode",
                table: "ResearchEvents",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScenarioId",
                table: "ResearchEvents",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TaskAttemptId",
                table: "ResearchEvents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaskOutcome",
                table: "ResearchEvents",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResearchEvents_TaskAttemptId",
                table: "ResearchEvents",
                column: "TaskAttemptId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ResearchEvents_TaskAttemptId",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "AssistanceUsed",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "ElapsedMs",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "ErrorCode",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "ScenarioId",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "TaskAttemptId",
                table: "ResearchEvents");

            migrationBuilder.DropColumn(
                name: "TaskOutcome",
                table: "ResearchEvents");
        }
    }
}

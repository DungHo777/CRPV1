using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRPV1.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSurveyResponses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SurveyResponses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ConsentsToResearch = table.Column<bool>(type: "bit", nullable: false),
                    IsUniversityStudent = table.Column<bool>(type: "bit", nullable: false),
                    IsAtLeast18 = table.Column<bool>(type: "bit", nullable: false),
                    AgeGroup = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OnlineUsageFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    QueueSystemUsageFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PreviousSystemTypes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PreviousDifficulties = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NeededSupports = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TaskCompletionRating = table.Column<int>(type: "int", nullable: false),
                    QueueInformationRating = table.Column<int>(type: "int", nullable: false),
                    WaitTimeRating = table.Column<int>(type: "int", nullable: false),
                    SystemNotificationsRating = table.Column<int>(type: "int", nullable: false),
                    ConfidenceRating = table.Column<int>(type: "int", nullable: false),
                    ReadabilityRating = table.Column<int>(type: "int", nullable: false),
                    SatisfactionRating = table.Column<int>(type: "int", nullable: false),
                    TaskFitRating = table.Column<int>(type: "int", nullable: false),
                    DifficultiesDescription = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ImprovementSuggestions = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SurveyResponses", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SurveyResponses_StudentId",
                table: "SurveyResponses",
                column: "StudentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SurveyResponses");

        }
    }
}

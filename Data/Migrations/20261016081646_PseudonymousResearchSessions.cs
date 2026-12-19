using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRPV1.Data.Migrations
{
    /// <inheritdoc />
    public partial class PseudonymousResearchSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "StudentId",
                table: "UsabilityRatings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "ParticipantId",
                table: "UsabilityRatings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ResearchSessionId",
                table: "UsabilityRatings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "StudentId",
                table: "ExperimentTaskAttempts",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "ParticipantId",
                table: "ExperimentTaskAttempts",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ResearchSessionId",
                table: "ExperimentTaskAttempts",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                CREATE TABLE #ResearchParticipantMap
                (
                    StudentId nvarchar(450) NOT NULL PRIMARY KEY,
                    ParticipantId nvarchar(32) NOT NULL,
                    ResearchSessionId nvarchar(32) NOT NULL
                );

                INSERT INTO #ResearchParticipantMap (StudentId, ParticipantId, ResearchSessionId)
                SELECT StudentId,
                       LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')),
                       LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))
                FROM
                (
                    SELECT StudentId FROM dbo.ExperimentTaskAttempts WHERE StudentId IS NOT NULL
                    UNION
                    SELECT StudentId FROM dbo.UsabilityRatings WHERE StudentId IS NOT NULL
                ) AS ExistingParticipants;

                UPDATE attempts
                SET ParticipantId = participantMap.ParticipantId,
                    ResearchSessionId = participantMap.ResearchSessionId
                FROM dbo.ExperimentTaskAttempts AS attempts
                INNER JOIN #ResearchParticipantMap AS participantMap ON participantMap.StudentId = attempts.StudentId;

                UPDATE ratings
                SET ParticipantId = participantMap.ParticipantId,
                    ResearchSessionId = participantMap.ResearchSessionId
                FROM dbo.UsabilityRatings AS ratings
                INNER JOIN #ResearchParticipantMap AS participantMap ON participantMap.StudentId = ratings.StudentId;

                UPDATE dbo.ExperimentTaskAttempts
                SET ParticipantId = LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')),
                    ResearchSessionId = LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))
                WHERE ParticipantId = '';

                UPDATE dbo.UsabilityRatings
                SET ParticipantId = LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')),
                    ResearchSessionId = LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''))
                WHERE ParticipantId = '';

                UPDATE dbo.ExperimentTaskAttempts SET StudentId = NULL WHERE StudentId IS NOT NULL;
                UPDATE dbo.UsabilityRatings SET StudentId = NULL WHERE StudentId IS NOT NULL;
                """);

            migrationBuilder.CreateTable(
                name: "ResearchEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParticipantId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ResearchSessionId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    InterfaceVersion = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    TaskKey = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ServiceName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UsabilityRatings_ParticipantId_ResearchSessionId_SubmittedAtUtc",
                table: "UsabilityRatings",
                columns: new[] { "ParticipantId", "ResearchSessionId", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentTaskAttempts_ParticipantId_ResearchSessionId_StartedAtUtc",
                table: "ExperimentTaskAttempts",
                columns: new[] { "ParticipantId", "ResearchSessionId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ResearchEvents_ParticipantId_ResearchSessionId_OccurredAtUtc",
                table: "ResearchEvents",
                columns: new[] { "ParticipantId", "ResearchSessionId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResearchEvents");

            migrationBuilder.DropIndex(
                name: "IX_UsabilityRatings_ParticipantId_ResearchSessionId_SubmittedAtUtc",
                table: "UsabilityRatings");

            migrationBuilder.DropIndex(
                name: "IX_ExperimentTaskAttempts_ParticipantId_ResearchSessionId_StartedAtUtc",
                table: "ExperimentTaskAttempts");

            migrationBuilder.DropColumn(
                name: "ParticipantId",
                table: "UsabilityRatings");

            migrationBuilder.DropColumn(
                name: "ResearchSessionId",
                table: "UsabilityRatings");

            migrationBuilder.DropColumn(
                name: "ParticipantId",
                table: "ExperimentTaskAttempts");

            migrationBuilder.DropColumn(
                name: "ResearchSessionId",
                table: "ExperimentTaskAttempts");

            migrationBuilder.AlterColumn<string>(
                name: "StudentId",
                table: "UsabilityRatings",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "StudentId",
                table: "ExperimentTaskAttempts",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}

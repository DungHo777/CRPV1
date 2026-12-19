using CRPV1.Controllers;
using CRPV1.Data;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;

namespace CRPV1.Tests;

public sealed class ResearchLogsAndEventTests : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly ApplicationDbContext db;
    private readonly ResearchSessionService sessionService;
    private readonly ResearchEventLogger eventLogger;

    public ResearchLogsAndEventTests()
    {
        connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        db = new ApplicationDbContext(options);
        db.Database.EnsureCreated();

        sessionService = new ResearchSessionService(DataProtectionProvider.Create("CRPV1.Tests"));
        eventLogger = new ResearchEventLogger(db, sessionService);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    [Fact]
    public async Task ResearchEventLogger_RecordsSpecificErrorEventsAndUsabilityResponse()
    {
        var httpContext = new DefaultHttpContext();
        await eventLogger.RecordAsync(httpContext, "V2", "wrong_selection", "queue-number", "Academic Advising");
        await eventLogger.RecordAsync(httpContext, "V2", "validation_error", "accessibility", "invalid_form");
        await eventLogger.RecordAsync(httpContext, "V2", "navigation_error", outcome: "ticket_not_found");
        await eventLogger.RecordAsync(httpContext, "V2", "usability_response", outcome: "5");
        await eventLogger.RecordAsync(httpContext, "V2", "task_failed", "counter", "failed");

        var events = await db.ResearchEvents.ToListAsync();
        Assert.Equal(8, events.Count);
        Assert.Contains(events, e => e.EventType == "wrong_selection" && e.Outcome == "Academic Advising");
        Assert.Contains(events, e => e.EventType == "wrong_selection" && e.ErrorCode == "wrong_selection");
        Assert.Contains(events, e => e.EventType == "task_error" && e.ErrorCode == "wrong_selection");
        Assert.Contains(events, e => e.EventType == "validation_error" && e.Outcome == "invalid_form");
        Assert.Contains(events, e => e.EventType == "navigation_error" && e.Outcome == "ticket_not_found");
        Assert.Contains(events, e => e.EventType == "usability_response" && e.Outcome == "5");
        Assert.Contains(events, e => e.EventType == "task_failed" && e.Outcome == "failed");
    }

    [Fact]
    public async Task ExperimentController_FailAction_MarksTaskFailedAndLogsEvent()
    {
        var (controller, session) = CreateControllerWithSession();

        var attempt = new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = "queue-position",
            InterfaceVersion = "V2",
            StartedAtUtc = DateTime.UtcNow
        };
        db.ExperimentTaskAttempts.Add(attempt);
        await db.SaveChangesAsync();

        var result = await controller.Fail(attempt.Id, assistanceUsed: true);
        Assert.IsType<RedirectToActionResult>(result);

        var updated = await db.ExperimentTaskAttempts.FindAsync(attempt.Id);
        Assert.NotNull(updated?.CompletedAtUtc);

        var failureEvent = await db.ResearchEvents
            .SingleOrDefaultAsync(e => e.TaskKey == "queue-position" && e.EventType == "task_failed");
        Assert.NotNull(failureEvent);
        Assert.Equal("failed", failureEvent.Outcome);
        Assert.Equal(attempt.Id, failureEvent.TaskAttemptId);
        Assert.Equal("Failed", failureEvent.TaskOutcome);
        Assert.Equal(true, failureEvent.AssistanceUsed);
        Assert.NotNull(failureEvent.ElapsedMs);
        Assert.Equal("queue-position", failureEvent.ScenarioId);
    }

    [Fact]
    public async Task ExperimentController_RecordSpecificError_IncrementsErrorAndLogsEvent()
    {
        var (controller, session) = CreateControllerWithSession();

        var attempt = new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = "queue-number",
            InterfaceVersion = "V1",
            StartedAtUtc = DateTime.UtcNow,
            PredefinedErrorCount = 0
        };
        db.ExperimentTaskAttempts.Add(attempt);
        await db.SaveChangesAsync();

        var result = await controller.RecordSpecificError(attempt.Id, "wrong_selection");
        Assert.IsType<RedirectToActionResult>(result);

        var updated = await db.ExperimentTaskAttempts.FindAsync(attempt.Id);
        Assert.Equal(1, updated?.PredefinedErrorCount);

        var errorEvent = await db.ResearchEvents
            .SingleOrDefaultAsync(e => e.TaskKey == "queue-number" && e.EventType == "wrong_selection");
        Assert.NotNull(errorEvent);
        Assert.Equal(attempt.Id, errorEvent.TaskAttemptId);
        Assert.Equal("wrong_selection", errorEvent.ErrorCode);
    }

    [Fact]
    public async Task ExperimentController_LogsAction_ComputesMetricsAccurately()
    {
        var (controller, session) = CreateControllerWithSession();

        var attempt1 = new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = "queue-number",
            InterfaceVersion = "V1",
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-2),
            CompletedAtUtc = DateTime.UtcNow,
            PredefinedErrorCount = 1
        };
        var attempt2 = new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = "waiting-time",
            InterfaceVersion = "V1",
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-1),
            CompletedAtUtc = DateTime.UtcNow,
            PredefinedErrorCount = 0
        };
        db.ExperimentTaskAttempts.AddRange(attempt1, attempt2);
        db.UsabilityRatings.Add(new UsabilityRating
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            InterfaceVersion = "V1",
            Rating = 4,
            SubmittedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await controller.Logs(null, null, null, null);
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ResearchLogsViewModel>(viewResult.Model);

        Assert.Equal(2, model.TotalAttempts);
        Assert.Equal(100.0, model.CompletionRate);
        Assert.Equal(4.0, model.AverageUsabilityRating);
    }

    [Fact]
    public async Task ExperimentController_ExportMetrics_ReturnsCsvWithAllMetricColumns()
    {
        var (controller, session) = CreateControllerWithSession();

        db.ExperimentTaskAttempts.Add(new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = "queue-number",
            InterfaceVersion = "V2",
            StartedAtUtc = DateTime.UtcNow.AddSeconds(-45),
            CompletedAtUtc = DateTime.UtcNow,
            PredefinedErrorCount = 2
        });
        await db.SaveChangesAsync();

        var result = await controller.ExportMetrics(null);
        var fileResult = Assert.IsType<FileContentResult>(result);
        var csv = Encoding.UTF8.GetString(fileResult.FileContents);

        Assert.Contains("participant_id,research_session_id,interface_version,task_key", csv);
        Assert.Contains("duration_seconds,status,total_errors,wrong_selection_errors,validation_errors,navigation_errors,predefined_errors,usability_rating", csv);
        Assert.Contains("queue-number", csv);
        Assert.Contains("completed", csv);
    }

    private (ExperimentController Controller, ResearchSessionContext Session) CreateControllerWithSession()
    {
        var tempContext = new DefaultHttpContext();
        var session = sessionService.GetOrCreate(tempContext);
        var setCookie = string.Join(';', tempContext.Response.Headers["Set-Cookie"].ToArray());
        var participantCookie = ReadCookie(setCookie, "crpv1-research-participant");
        var sessionCookie = ReadCookie(setCookie, "crpv1-research-session");

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["Cookie"] =
            $"crpv1-research-participant={participantCookie}; crpv1-research-session={sessionCookie}";

        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
            new Claim(ClaimTypes.Name, "test@student.edu"),
            new Claim(ClaimTypes.Role, "Researcher")
        }, "TestAuth");
        httpContext.User = new ClaimsPrincipal(identity);

        var controller = new ExperimentController(db, sessionService, eventLogger)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };

        return (controller, session);
    }

    private static string ReadCookie(string header, string name)
    {
        var match = Regex.Match(header, $@"{Regex.Escape(name)}=([^;]+)");
        Assert.True(match.Success, $"Cookie {name} was not set.");
        return match.Groups[1].Value;
    }
}

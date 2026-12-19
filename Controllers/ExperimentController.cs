using System.Security.Claims;
using System.Text;
using CRPV1.Data;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Controllers;

[Authorize]
public sealed class ExperimentController(
    ApplicationDbContext db,
    ResearchSessionService researchSessions,
    ResearchEventLogger eventLogger) : Controller
{
    private static readonly TimeSpan TaskTimeout = TimeSpan.FromMinutes(30);

    private static readonly ExperimentTaskDefinition[] TaskDefinitions =
    [
        new() { Key = "queue-number", Title = "Lấy số thứ tự", Instructions = "Tham gia hàng đợi Bảng điểm học tập và tìm số thứ tự được cấp cho bạn." },
        new() { Key = "queue-position", Title = "Tìm vị trí trong hàng đợi", Instructions = "Mở Hàng đợi của tôi và xác định có bao nhiêu người ở phía trước bạn." },
        new() { Key = "waiting-time", Title = "Kiểm tra thời gian chờ dự kiến", Instructions = "Tìm thời gian chờ dự kiến của bạn tính bằng phút." },
        new() { Key = "counter", Title = "Xác định khi nào cần đến quầy", Instructions = "Tìm trạng thái hàng đợi cho biết bạn cần đến quầy dịch vụ." },
        new() { Key = "accessibility", Title = "Tìm hoặc thay đổi tùy chọn khả năng truy cập", Instructions = "Mở Cài đặt khả năng truy cập và lưu một tùy chọn." }
    ];

    public async Task<IActionResult> Tasks(string version = "V1")
    {
        version = NormalizeVersion(version);
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempts = await db.ExperimentTaskAttempts
            .Where(attempt => attempt.ParticipantId == session.ParticipantId &&
                attempt.ResearchSessionId == session.ResearchSessionId &&
                attempt.InterfaceVersion == version)
            .OrderByDescending(attempt => attempt.StartedAtUtc)
            .ToListAsync();
        return View(new ResearchTasksViewModel
        {
            InterfaceVersion = version,
            Tasks = TaskDefinitions,
            Attempts = attempts
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(string taskKey, string version = "V1")
    {
        version = NormalizeVersion(version);
        var definition = TaskDefinitions.SingleOrDefault(task => task.Key == taskKey);
        if (definition is null)
        {
            return NotFound();
        }

        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = new ExperimentTaskAttempt
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            TaskKey = definition.Key,
            InterfaceVersion = version,
            StartedAtUtc = DateTime.UtcNow
        };
        db.ExperimentTaskAttempts.Add(attempt);
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, version, "task_started", definition.Key, "started",
            taskAttemptId: attempt.Id, scenarioId: definition.Key);
        return RedirectToAction(nameof(Task), new { id = attempt.Id });
    }

    public async Task<IActionResult> Task(int id)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId);
        if (attempt is null)
        {
            return NotFound();
        }
        if (attempt.CompletedAtUtc is null && DateTime.UtcNow - attempt.StartedAtUtc >= TaskTimeout)
        {
            var timedOutAtUtc = DateTime.UtcNow;
            attempt.CompletedAtUtc = timedOutAtUtc;
            await db.SaveChangesAsync();
            await eventLogger.RecordAsync(
                HttpContext, attempt.InterfaceVersion, "task_timed_out", attempt.TaskKey, "timeout",
                taskAttemptId: attempt.Id, taskOutcome: "Timeout",
                elapsedMs: GetElapsedMilliseconds(attempt.StartedAtUtc, timedOutAtUtc), scenarioId: attempt.TaskKey);
            return RedirectToAction(nameof(Tasks), new { version = attempt.InterfaceVersion });
        }
        ViewBag.Definition = TaskDefinitions.Single(task => task.Key == attempt.TaskKey);
        return View(attempt);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Abandon(int id)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId &&
            item.CompletedAtUtc == null);
        if (attempt is null)
        {
            return NotFound();
        }

        var abandonedAtUtc = DateTime.UtcNow;
        attempt.CompletedAtUtc = abandonedAtUtc;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, attempt.InterfaceVersion, "task_abandoned", attempt.TaskKey, "abandoned",
            taskAttemptId: attempt.Id, taskOutcome: "Abandoned",
            elapsedMs: GetElapsedMilliseconds(attempt.StartedAtUtc, abandonedAtUtc), scenarioId: attempt.TaskKey);
        return RedirectToAction(nameof(Tasks), new { version = attempt.InterfaceVersion });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordError(int id)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId &&
            item.CompletedAtUtc == null);
        if (attempt is null)
        {
            return NotFound();
        }

        attempt.PredefinedErrorCount++;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, attempt.InterfaceVersion, "task_error", attempt.TaskKey, "predefined_error",
            taskAttemptId: attempt.Id, errorCode: "task_error", scenarioId: attempt.TaskKey);
        return RedirectToAction(nameof(Task), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Fail(int id, bool assistanceUsed)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId &&
            item.CompletedAtUtc == null);
        if (attempt is null)
        {
            return NotFound();
        }

        var completedAtUtc = DateTime.UtcNow;
        attempt.CompletedAtUtc = completedAtUtc;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, attempt.InterfaceVersion, "task_failed", attempt.TaskKey, "failed",
            taskAttemptId: attempt.Id, taskOutcome: "Failed", assistanceUsed: assistanceUsed,
            elapsedMs: GetElapsedMilliseconds(attempt.StartedAtUtc, completedAtUtc), scenarioId: attempt.TaskKey);
        if (assistanceUsed)
        {
            await eventLogger.RecordAsync(HttpContext, attempt.InterfaceVersion, "assistance_provided",
                attempt.TaskKey, "used", taskAttemptId: attempt.Id, assistanceUsed: true, scenarioId: attempt.TaskKey);
        }
        if (TempData is not null)
        {
            TempData["Notice"] = "Tác vụ đã được đánh dấu là chưa hoàn thành / thất bại.";
        }
        return RedirectToAction(nameof(Tasks), new { version = attempt.InterfaceVersion });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordSpecificError(int id, string errorType)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId &&
            item.CompletedAtUtc == null);
        if (attempt is null)
        {
            return NotFound();
        }

        var validErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "wrong_selection",
            "validation_error",
            "navigation_error",
            "task_error"
        };
        var normalizedError = validErrors.Contains(errorType) ? errorType.ToLowerInvariant() : "task_error";

        attempt.PredefinedErrorCount++;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, attempt.InterfaceVersion, normalizedError, attempt.TaskKey, "error",
            taskAttemptId: attempt.Id, errorCode: normalizedError, scenarioId: attempt.TaskKey);
        if (TempData is not null)
        {
            TempData["Notice"] = $"Observed error recorded: {normalizedError}.";
        }
        return RedirectToAction(nameof(Task), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, bool assistanceUsed)
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempt = await db.ExperimentTaskAttempts.SingleOrDefaultAsync(item =>
            item.Id == id &&
            item.ParticipantId == session.ParticipantId &&
            item.ResearchSessionId == session.ResearchSessionId &&
            item.CompletedAtUtc == null);
        if (attempt is null)
        {
            return NotFound();
        }

        var completedAtUtc = DateTime.UtcNow;
        attempt.CompletedAtUtc = completedAtUtc;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(
            HttpContext, attempt.InterfaceVersion, "task_completed", attempt.TaskKey, "success",
            taskAttemptId: attempt.Id, taskOutcome: "Success", assistanceUsed: assistanceUsed,
            elapsedMs: GetElapsedMilliseconds(attempt.StartedAtUtc, completedAtUtc), scenarioId: attempt.TaskKey);
        if (assistanceUsed)
        {
            await eventLogger.RecordAsync(HttpContext, attempt.InterfaceVersion, "assistance_provided",
                attempt.TaskKey, "used", taskAttemptId: attempt.Id, assistanceUsed: true, scenarioId: attempt.TaskKey);
        }
        return RedirectToAction(nameof(Tasks), new { version = attempt.InterfaceVersion });
    }

    [HttpGet]
    public IActionResult Rating(string version = "V1")
    {
        ViewData["InterfaceVersion"] = NormalizeVersion(version);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rating(int rating, string? comment, string version = "V1")
    {
        version = NormalizeVersion(version);
        if (rating is < 1 or > 5 || (comment?.Length ?? 0) > 1000)
        {
            ModelState.AddModelError(string.Empty, "Hãy chọn đánh giá từ 1 đến 5. Nhận xét không được dài quá 1000 ký tự.");
            ViewData["InterfaceVersion"] = version;
            await eventLogger.RecordAsync(HttpContext, version, "validation_error", outcome: "invalid_rating");
            return View();
        }

        var session = researchSessions.GetOrCreate(HttpContext);
        db.UsabilityRatings.Add(new UsabilityRating
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            InterfaceVersion = version,
            Rating = rating,
            Comment = comment,
            SubmittedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(HttpContext, version, "usability_response", outcome: rating.ToString());
        await eventLogger.RecordAsync(HttpContext, version, "usability_rating_submitted", outcome: rating.ToString());
        TempData["Notice"] = "Đánh giá khả năng sử dụng của bạn đã được ghi nhận.";
        return RedirectToAction(nameof(Tasks), new { version });
    }

    [HttpGet]
    public async Task<IActionResult> Export()
    {
        var session = researchSessions.GetOrCreate(HttpContext);
        var attempts = await db.ExperimentTaskAttempts
            .Where(attempt => attempt.ParticipantId == session.ParticipantId &&
                attempt.ResearchSessionId == session.ResearchSessionId)
            .OrderBy(attempt => attempt.StartedAtUtc)
            .ToListAsync();
        var ratings = await db.UsabilityRatings
            .Where(rating => rating.ParticipantId == session.ParticipantId &&
                rating.ResearchSessionId == session.ResearchSessionId)
            .OrderBy(rating => rating.SubmittedAtUtc)
            .ToListAsync();
        var events = await db.ResearchEvents
            .Where(researchEvent => researchEvent.ParticipantId == session.ParticipantId &&
                researchEvent.ResearchSessionId == session.ResearchSessionId)
            .OrderBy(researchEvent => researchEvent.OccurredAtUtc)
            .ToListAsync();

        var csv = new StringBuilder("record_type,event_id,task_attempt_id,participant_id,research_session_id,interface_version,timestamp_utc,scenario_id,task_key,event_type,error_code,task_outcome,assistance_used,elapsed_ms,outcome,service_name,duration_seconds,predefined_errors,rating\r\n");
        foreach (var attempt in attempts)
        {
            var isFailed = events.Any(e => e.TaskKey == attempt.TaskKey && e.EventType == "task_failed");
            var outcome = isFailed ? "failed" : (attempt.CompletedAtUtc is null ? "incomplete" : "completed");
            var duration = attempt.CompletedAtUtc is null
                ? ""
                : (attempt.CompletedAtUtc.Value - attempt.StartedAtUtc).TotalSeconds.ToString("F0");
            var completionEvent = events.LastOrDefault(e => e.TaskAttemptId == attempt.Id && e.TaskOutcome != null);
            AppendCsvRow(csv, "task", completionEvent?.Id.ToString() ?? "", attempt.Id.ToString(), session,
                attempt.InterfaceVersion, attempt.StartedAtUtc, attempt.TaskKey, attempt.TaskKey,
                "task_attempt", "", completionEvent?.TaskOutcome ?? outcome,
                completionEvent?.AssistanceUsed?.ToString() ?? "", completionEvent?.ElapsedMs?.ToString() ?? "",
                outcome, "", duration, attempt.PredefinedErrorCount.ToString(), "");
        }
        foreach (var rating in ratings)
        {
            AppendCsvRow(csv, "rating", "", "", session, rating.InterfaceVersion, rating.SubmittedAtUtc,
                "", "", "usability_rating", "", "", "", "", "submitted", "", "", "", rating.Rating.ToString());
        }
        foreach (var researchEvent in events)
        {
            AppendCsvRow(csv, "event", researchEvent.Id.ToString(), researchEvent.TaskAttemptId?.ToString() ?? "", session,
                researchEvent.InterfaceVersion, researchEvent.OccurredAtUtc, researchEvent.ScenarioId ?? "",
                researchEvent.TaskKey ?? "", researchEvent.EventType, researchEvent.ErrorCode ?? "",
                researchEvent.TaskOutcome ?? "", researchEvent.AssistanceUsed?.ToString() ?? "",
                researchEvent.ElapsedMs?.ToString() ?? "", researchEvent.Outcome ?? "",
                researchEvent.ServiceName ?? "", "", "", "");
        }

        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", "research-session.csv");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Logs(string? participantId, string? version, string? taskKey, string? eventType)
    {
        var isResearcher = User.IsInRole("Researcher") || User.IsInRole("Admin");
        ViewBag.IsResearcher = isResearcher;

        var eventsQuery = db.ResearchEvents.AsQueryable();
        var attemptsQuery = db.ExperimentTaskAttempts.AsQueryable();
        var ratingsQuery = db.UsabilityRatings.AsQueryable();

        var distinctParticipants = await db.ResearchEvents
            .Select(e => e.ParticipantId)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync();

        var distinctEventTypes = await db.ResearchEvents
            .Select(e => e.EventType)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(participantId))
        {
            eventsQuery = eventsQuery.Where(e => e.ParticipantId == participantId);
            attemptsQuery = attemptsQuery.Where(a => a.ParticipantId == participantId);
            ratingsQuery = ratingsQuery.Where(r => r.ParticipantId == participantId);
        }

        if (!string.IsNullOrWhiteSpace(version) && (version == "V1" || version == "V2"))
        {
            eventsQuery = eventsQuery.Where(e => e.InterfaceVersion == version);
            attemptsQuery = attemptsQuery.Where(a => a.InterfaceVersion == version);
            ratingsQuery = ratingsQuery.Where(r => r.InterfaceVersion == version);
        }

        if (!string.IsNullOrWhiteSpace(taskKey))
        {
            eventsQuery = eventsQuery.Where(e => e.TaskKey == taskKey);
            attemptsQuery = attemptsQuery.Where(a => a.TaskKey == taskKey);
        }

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            eventsQuery = eventsQuery.Where(e => e.EventType == eventType);
        }

        var events = await eventsQuery.OrderByDescending(e => e.OccurredAtUtc).Take(500).ToListAsync();
        var attempts = await attemptsQuery.OrderByDescending(a => a.StartedAtUtc).ToListAsync();
        var ratings = await ratingsQuery.OrderByDescending(r => r.SubmittedAtUtc).ToListAsync();

        var viewModel = new ResearchLogsViewModel
        {
            SelectedParticipantId = participantId,
            SelectedVersion = version,
            SelectedTaskKey = taskKey,
            SelectedEventType = eventType,
            Participants = distinctParticipants,
            EventTypes = distinctEventTypes,
            TaskDefinitions = TaskDefinitions,
            Events = events,
            Attempts = attempts,
            Ratings = ratings
        };

        return View(viewModel);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GrantResearcherAccess(
        [FromServices] Microsoft.AspNetCore.Identity.UserManager<AppUser> userManager,
        [FromServices] Microsoft.AspNetCore.Identity.SignInManager<AppUser> signInManager)
    {
        var user = await userManager.GetUserAsync(User);
        if (user != null)
        {
            if (!await userManager.IsInRoleAsync(user, "Researcher"))
            {
                await userManager.AddToRoleAsync(user, "Researcher");
                await signInManager.RefreshSignInAsync(user);
                TempData["Notice"] = "You have been granted the Researcher role.";
            }
        }
        return RedirectToAction(nameof(Logs));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> ExportAll(string? participantId, string? version, string? taskKey, string? eventType, string format = "csv")
    {
        var eventsQuery = db.ResearchEvents.AsQueryable();

        if (!string.IsNullOrWhiteSpace(participantId))
            eventsQuery = eventsQuery.Where(e => e.ParticipantId == participantId);
        if (!string.IsNullOrWhiteSpace(version) && (version == "V1" || version == "V2"))
            eventsQuery = eventsQuery.Where(e => e.InterfaceVersion == version);
        if (!string.IsNullOrWhiteSpace(taskKey))
            eventsQuery = eventsQuery.Where(e => e.TaskKey == taskKey);
        if (!string.IsNullOrWhiteSpace(eventType))
            eventsQuery = eventsQuery.Where(e => e.EventType == eventType);

        var events = await eventsQuery.OrderBy(e => e.OccurredAtUtc).ToListAsync();

        var csv = new StringBuilder("\uFEFFrecord_type,event_id,task_attempt_id,participant_id,research_session_id,interface_version,timestamp_utc,scenario_id,task_key,event_type,error_code,task_outcome,assistance_used,elapsed_ms,outcome,service_name\r\n");
        foreach (var ev in events)
        {
            var cols = new[]
            {
                "event",
                ev.Id.ToString(),
                ev.TaskAttemptId?.ToString() ?? "",
                ev.ParticipantId,
                ev.ResearchSessionId,
                ev.InterfaceVersion,
                ev.OccurredAtUtc.ToString("O"),
                ev.ScenarioId ?? "",
                ev.TaskKey ?? "",
                ev.EventType,
                ev.ErrorCode ?? "",
                ev.TaskOutcome ?? "",
                ev.AssistanceUsed?.ToString() ?? "",
                ev.ElapsedMs?.ToString() ?? "",
                ev.Outcome ?? "",
                ev.ServiceName ?? ""
            };
            csv.AppendLine(string.Join(',', cols.Select(CsvEscape)));
        }

        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", $"research-all-events-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> ExportMetrics(string? version, string format = "csv")
    {
        var attemptsQuery = db.ExperimentTaskAttempts.AsQueryable();
        if (!string.IsNullOrWhiteSpace(version) && (version == "V1" || version == "V2"))
            attemptsQuery = attemptsQuery.Where(a => a.InterfaceVersion == version);

        var attempts = await attemptsQuery.OrderBy(a => a.StartedAtUtc).ToListAsync();
        var allEvents = await db.ResearchEvents.ToListAsync();
        var allRatings = await db.UsabilityRatings.ToListAsync();

        var csv = new StringBuilder("\uFEFFparticipant_id,research_session_id,interface_version,task_key,started_at_utc,completed_at_utc,duration_seconds,status,total_errors,wrong_selection_errors,validation_errors,navigation_errors,predefined_errors,usability_rating\r\n");

        foreach (var a in attempts)
        {
            var taskEvents = allEvents.Where(e => e.ParticipantId == a.ParticipantId && e.TaskKey == a.TaskKey).ToList();
            var isFailed = taskEvents.Any(e => e.EventType == "task_failed");
            var status = isFailed ? "failed" : (a.CompletedAtUtc != null ? "completed" : "incomplete");
            var duration = a.CompletedAtUtc != null ? (a.CompletedAtUtc.Value - a.StartedAtUtc).TotalSeconds.ToString("F0") : "";
            var wrongSelect = taskEvents.Count(e => e.EventType == "wrong_selection");
            var validationErr = taskEvents.Count(e => e.EventType == "validation_error");
            var navErr = taskEvents.Count(e => e.EventType == "navigation_error");
            var totalErrors = a.PredefinedErrorCount + wrongSelect + validationErr + navErr;
            var rating = allRatings.FirstOrDefault(r => r.ParticipantId == a.ParticipantId && r.InterfaceVersion == a.InterfaceVersion)?.Rating.ToString() ?? "";

            var cols = new[]
            {
                a.ParticipantId,
                a.ResearchSessionId,
                a.InterfaceVersion,
                a.TaskKey,
                a.StartedAtUtc.ToString("O"),
                a.CompletedAtUtc?.ToString("O") ?? "",
                duration,
                status,
                totalErrors.ToString(),
                wrongSelect.ToString(),
                validationErr.ToString(),
                navErr.ToString(),
                a.PredefinedErrorCount.ToString(),
                rating
            };
            csv.AppendLine(string.Join(',', cols.Select(CsvEscape)));
        }

        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", $"research-task-metrics-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    private static void AppendCsvRow(
        StringBuilder csv,
        string recordType,
        string eventId,
        string taskAttemptId,
        ResearchSessionContext session,
        string version,
        DateTime timestamp,
        string scenarioId,
        string taskKey,
        string eventType,
        string errorCode,
        string taskOutcome,
        string assistanceUsed,
        string elapsedMs,
        string outcome,
        string serviceName,
        string duration,
        string errors,
        string rating)
    {
        var columns = new[]
        {
            recordType, eventId, taskAttemptId, session.ParticipantId, session.ResearchSessionId, version,
            timestamp.ToString("O"), scenarioId, taskKey, eventType, errorCode, taskOutcome,
            assistanceUsed, elapsedMs, outcome, serviceName, duration, errors, rating
        };
        csv.AppendLine(string.Join(',', columns.Select(CsvEscape)));
    }

    private static string CsvEscape(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private static string NormalizeVersion(string version) =>
        string.Equals(version, "V2", StringComparison.OrdinalIgnoreCase) ? "V2" : "V1";

    private static long GetElapsedMilliseconds(DateTime startedAtUtc, DateTime completedAtUtc) =>
        Math.Max(0, (long)(completedAtUtc - startedAtUtc).TotalMilliseconds);
}


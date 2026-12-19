using System.Security.Cryptography;
using System.Security.Claims;
using CRPV1.Data;
using CRPV1.Models;
using Microsoft.AspNetCore.DataProtection;

namespace CRPV1.Services;

public sealed class ResearchSessionService(IDataProtectionProvider protectionProvider)
{
    private const string ParticipantCookieName = "crpv1-research-participant";
    private const string SessionCookieName = "crpv1-research-session";
    private readonly IDataProtector protector = protectionProvider.CreateProtector("CRPV1.ResearchSession.v1");

    public ResearchSessionContext GetOrCreate(HttpContext context)
    {
        var authenticatedParticipantId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var participantId = authenticatedParticipantId ?? ReadIdentifier(context, ParticipantCookieName);
        var sessionId = ReadIdentifier(context, SessionCookieName);
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            Path = "/"
        };

        if (participantId is not null && authenticatedParticipantId is not null)
        {
            context.Response.Cookies.Append(
                ParticipantCookieName,
                protector.Protect(participantId),
                new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    Path = "/",
                    MaxAge = TimeSpan.FromDays(90)
                });
        }
        else if (participantId is null)
        {
            participantId = CreateIdentifier();
            context.Response.Cookies.Append(
                ParticipantCookieName,
                protector.Protect(participantId),
                new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    Path = "/",
                    MaxAge = TimeSpan.FromDays(90)
                });
        }
        if (sessionId is null)
        {
            sessionId = CreateIdentifier();
            context.Response.Cookies.Append(
                SessionCookieName,
                protector.Protect(sessionId),
                cookieOptions);
        }

        return new ResearchSessionContext(participantId, sessionId);
    }

    private string? ReadIdentifier(HttpContext context, string cookieName)
    {
        if (!context.Request.Cookies.TryGetValue(cookieName, out var protectedValue))
        {
            return null;
        }

        try
        {
            var value = protector.Unprotect(protectedValue);
            return Guid.TryParseExact(value, "N", out _) ? value : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static string CreateIdentifier() => Guid.NewGuid().ToString("N");
}

public sealed class ResearchEventLogger(ApplicationDbContext db, ResearchSessionService sessions)
{
    public Task RecordResearchErrorAsync(
        HttpContext context,
        string interfaceVersion,
        string errorCode,
        string? taskKey = null,
        int? taskAttemptId = null,
        string? outcome = null)
    {
        return RecordAsync(
            context,
            interfaceVersion,
            "task_error",
            taskKey,
            outcome ?? errorCode,
            taskAttemptId: taskAttemptId,
            errorCode: errorCode,
            scenarioId: taskKey);
    }

    public async Task RecordAsync(
        HttpContext context,
        string interfaceVersion,
        string eventType,
        string? taskKey = null,
        string? outcome = null,
        string? serviceName = null,
        int? taskAttemptId = null,
        string? taskOutcome = null,
        string? errorCode = null,
        bool? assistanceUsed = null,
        long? elapsedMs = null,
        string? scenarioId = null)
    {
        var session = sessions.GetOrCreate(context);
        db.ResearchEvents.Add(new ResearchEvent
        {
            ParticipantId = session.ParticipantId,
            ResearchSessionId = session.ResearchSessionId,
            InterfaceVersion = interfaceVersion,
            TaskAttemptId = taskAttemptId,
            EventType = eventType,
            TaskKey = taskKey,
            ScenarioId = scenarioId ?? taskKey,
            Outcome = outcome,
            TaskOutcome = taskOutcome,
            ErrorCode = errorCode ?? (eventType is "wrong_selection" or "validation_error" or "navigation_error" or "task_error" ? eventType : null),
            AssistanceUsed = assistanceUsed,
            ElapsedMs = elapsedMs,
            ServiceName = serviceName,
            OccurredAtUtc = DateTime.UtcNow
        });
        if (eventType is "wrong_selection" or "validation_error" or "navigation_error" && eventType != "task_error")
        {
            db.ResearchEvents.Add(new ResearchEvent
            {
                ParticipantId = session.ParticipantId,
                ResearchSessionId = session.ResearchSessionId,
                InterfaceVersion = interfaceVersion,
                TaskAttemptId = taskAttemptId,
                EventType = "task_error",
                TaskKey = taskKey,
                ScenarioId = scenarioId ?? taskKey,
                Outcome = outcome ?? eventType,
                ErrorCode = errorCode ?? eventType,
                ServiceName = serviceName,
                OccurredAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();
    }
}

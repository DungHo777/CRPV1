using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class StudentAccessViewModel
{
    [Required, RegularExpression(@"^[A-Za-z0-9._-]{3,30}$")]
    [Display(Name = "Số báo danh")]
    public string StudentNumber { get; set; } = "";
}

public sealed class SurveyViewModel
{
    public bool? ConsentsToResearch { get; set; }
    public bool? IsUniversityStudent { get; set; }
    public bool? IsAtLeast18 { get; set; }
    public string AgeGroup { get; set; } = "";
    public string OnlineUsageFrequency { get; set; } = "";
    public string QueueSystemUsageFrequency { get; set; } = "";
    public List<string> PreviousSystemTypes { get; set; } = [];
    public string? PreviousSystemOther { get; set; }
    public List<string> PreviousDifficulties { get; set; } = [];
    public string? PreviousDifficultiesOther { get; set; }
    public List<string> NeededSupports { get; set; } = [];
    public string? NeededSupportsOther { get; set; }
    public int? TaskCompletionRating { get; set; }
    public int? QueueInformationRating { get; set; }
    public int? WaitTimeRating { get; set; }
    public int? SystemNotificationsRating { get; set; }
    public int? ConfidenceRating { get; set; }
    public int? ReadabilityRating { get; set; }
    public int? SatisfactionRating { get; set; }
    public int? TaskFitRating { get; set; }
    public string? DifficultiesDescription { get; set; }
    public string? ImprovementSuggestions { get; set; }
}

public sealed class AdminAccessViewModel
{
    [Required, RegularExpression(@"^\d{6}$")]
    [Display(Name = "Số báo danh admin")]
    public string AdminNumber { get; set; } = "";
}

public sealed class SurveyExportFileViewModel
{
    public string FileName { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
    public long SizeBytes { get; init; }
}

public sealed class DashboardViewModel
{
    public string StudentName { get; set; } = "";
    public QueueSnapshot? ActiveQueue { get; set; }
}

public sealed class ExperimentTaskDefinition
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Instructions { get; init; } = "";
}

public sealed class V2DashboardViewModel
{
    public string StudentName { get; set; } = "";
    public V2QueuePresentation? ActiveQueue { get; set; }
}

public sealed record V2QueuePresentation(
    QueueSnapshot Snapshot,
    string? AdaptiveMessage,
    int DisplayWaitMinutes,
    int SimulatedDelayMinutes,
    string CounterLabel,
    bool VoiceAnnouncements);

public sealed class V2NotificationsViewModel
{
    public V2QueuePresentation? CurrentQueue { get; set; }
    public IReadOnlyList<QueueNotification> History { get; set; } = [];
}

public sealed class ResearchTasksViewModel
{
    public string InterfaceVersion { get; set; } = "V1";
    public IReadOnlyList<ExperimentTaskDefinition> Tasks { get; set; } = [];
    public IReadOnlyList<ExperimentTaskAttempt> Attempts { get; set; } = [];
}

public sealed class ResearchLogsViewModel
{
    public string? SelectedParticipantId { get; set; }
    public string? SelectedVersion { get; set; }
    public string? SelectedTaskKey { get; set; }
    public string? SelectedEventType { get; set; }

    public IReadOnlyList<string> Participants { get; set; } = [];
    public IReadOnlyList<string> EventTypes { get; set; } = [];
    public IReadOnlyList<ExperimentTaskDefinition> TaskDefinitions { get; set; } = [];

    public IReadOnlyList<ResearchEvent> Events { get; set; } = [];
    public IReadOnlyList<ExperimentTaskAttempt> Attempts { get; set; } = [];
    public IReadOnlyList<UsabilityRating> Ratings { get; set; } = [];

    public int TotalEvents => Events.Count;
    public int TotalAttempts => Attempts.Count;
    public int CompletedAttempts => Attempts.Count(a => a.CompletedAtUtc != null && !Events.Any(e => e.ParticipantId == a.ParticipantId && e.TaskKey == a.TaskKey && e.EventType == "task_failed"));
    public int FailedAttempts => Attempts.Count(a => Events.Any(e => e.ParticipantId == a.ParticipantId && e.TaskKey == a.TaskKey && e.EventType == "task_failed"));
    public double CompletionRate => TotalAttempts == 0 ? 0 : (double)CompletedAttempts / TotalAttempts * 100;
    public double AverageDurationSeconds => Attempts.Where(a => a.CompletedAtUtc != null).Select(a => (a.CompletedAtUtc!.Value - a.StartedAtUtc).TotalSeconds).DefaultIfEmpty(0).Average();
    public int TotalErrors => Attempts.Sum(a => a.PredefinedErrorCount) + Events.Count(e => e.EventType is "wrong_selection" or "validation_error" or "navigation_error");
    public double AverageUsabilityRating => Ratings.Select(r => (double)r.Rating).DefaultIfEmpty(0).Average();
}


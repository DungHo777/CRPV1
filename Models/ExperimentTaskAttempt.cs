using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class ExperimentTaskAttempt
{
    public int Id { get; set; }

    [Required, StringLength(450)]
    public string ParticipantId { get; set; } = "";

    [Required, StringLength(32)]
    public string ResearchSessionId { get; set; } = "";

    public string? StudentId { get; set; }

    [Required, StringLength(30)]
    public string TaskKey { get; set; } = "";

    [Required, StringLength(2)]
    public string InterfaceVersion { get; set; } = "V1";

    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    [Range(0, 1000)]
    public int PredefinedErrorCount { get; set; }
}

public sealed class UsabilityRating
{
    public int Id { get; set; }
    [Required, StringLength(450)]
    public string ParticipantId { get; set; } = "";
    [Required, StringLength(32)]
    public string ResearchSessionId { get; set; } = "";
    public string? StudentId { get; set; }
    [Required, StringLength(2)]
    public string InterfaceVersion { get; set; } = "V1";
    [Range(1, 5)]
    public int Rating { get; set; }
    [StringLength(1000)]
    public string? Comment { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
}

public sealed class ResearchEvent
{
    public int Id { get; set; }

    [Required, StringLength(450)]
    public string ParticipantId { get; set; } = "";

    [Required, StringLength(32)]
    public string ResearchSessionId { get; set; } = "";

    [Required, StringLength(2)]
    public string InterfaceVersion { get; set; } = "V1";

    public int? TaskAttemptId { get; set; }

    [Required, StringLength(40)]
    public string EventType { get; set; } = "";

    [StringLength(30)]
    public string? TaskKey { get; set; }

    [StringLength(30)]
    public string? ScenarioId { get; set; }

    [StringLength(20)]
    public string? Outcome { get; set; }

    [StringLength(20)]
    public string? TaskOutcome { get; set; }

    [StringLength(40)]
    public string? ErrorCode { get; set; }

    public bool? AssistanceUsed { get; set; }

    public long? ElapsedMs { get; set; }

    [StringLength(100)]
    public string? ServiceName { get; set; }

    public DateTime OccurredAtUtc { get; set; }
}

public sealed record ResearchSessionContext(string ParticipantId, string ResearchSessionId);

using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class SurveyResponse
{
    public int Id { get; set; }

    [Required, StringLength(450)]
    public string StudentId { get; set; } = "";

    public bool ConsentsToResearch { get; set; }
    public bool IsUniversityStudent { get; set; }
    public bool IsAtLeast18 { get; set; }

    [Required, StringLength(30)]
    public string AgeGroup { get; set; } = "";

    [Required, StringLength(50)]
    public string OnlineUsageFrequency { get; set; } = "";

    [Required, StringLength(50)]
    public string QueueSystemUsageFrequency { get; set; } = "";

    [StringLength(2000)]
    public string? PreviousSystemTypes { get; set; }

    [StringLength(2000)]
    public string? PreviousDifficulties { get; set; }

    [StringLength(2000)]
    public string? NeededSupports { get; set; }

    [Range(1, 5)] public int TaskCompletionRating { get; set; }
    [Range(1, 5)] public int QueueInformationRating { get; set; }
    [Range(1, 5)] public int WaitTimeRating { get; set; }
    [Range(1, 5)] public int SystemNotificationsRating { get; set; }
    [Range(1, 5)] public int ConfidenceRating { get; set; }
    [Range(1, 5)] public int ReadabilityRating { get; set; }
    [Range(1, 5)] public int SatisfactionRating { get; set; }
    [Range(1, 5)] public int TaskFitRating { get; set; }

    [StringLength(4000)] public string? DifficultiesDescription { get; set; }
    [StringLength(4000)] public string? ImprovementSuggestions { get; set; }

    public DateTime SubmittedAtUtc { get; set; }
}
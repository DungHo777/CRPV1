using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class AccessibilityPreference
{
    public int Id { get; set; }

    [Required]
    public string StudentId { get; set; } = "";

    [Required, StringLength(10)]
    public string TextSize { get; set; } = "Normal";

    public bool ReduceMotion { get; set; }
    public bool HighContrast { get; set; }
    public bool VoiceAnnouncements { get; set; }
}

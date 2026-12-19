using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class QueueNotification
{
    public int Id { get; set; }

    [Required]
    public string StudentId { get; set; } = "";

    public AppUser Student { get; set; } = null!;

    [Required, StringLength(250)]
    public string Message { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

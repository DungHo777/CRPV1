using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public enum QueueStatus
{
    Waiting,
    Called,
    Completed,
    Cancelled
}

public sealed class QueueTicket
{
    public int Id { get; set; }

    [Required]
    public string StudentId { get; set; } = "";

    public AppUser Student { get; set; } = null!;

    public int ServiceId { get; set; }
    public QueueServiceItem Service { get; set; } = null!;

    [Required, StringLength(20)]
    public string QueueNumber { get; set; } = "";

    public QueueStatus Status { get; set; } = QueueStatus.Waiting;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

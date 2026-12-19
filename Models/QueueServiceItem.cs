using System.ComponentModel.DataAnnotations;

namespace CRPV1.Models;

public sealed class QueueServiceItem
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, StringLength(400)]
    public string Description { get; set; } = "";

    [Range(1, 240)]
    public int AverageServiceMinutes { get; set; }

    [Required, StringLength(1)]
    public string NumberPrefix { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

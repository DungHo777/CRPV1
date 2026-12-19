using Microsoft.AspNetCore.Identity;

namespace CRPV1.Models;

public sealed class AppUser : IdentityUser
{
    public ICollection<QueueTicket> QueueTickets { get; set; } = new List<QueueTicket>();
    public ICollection<QueueNotification> Notifications { get; set; } = new List<QueueNotification>();
}

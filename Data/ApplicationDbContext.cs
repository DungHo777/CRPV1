using CRPV1.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    public DbSet<QueueServiceItem> Services => Set<QueueServiceItem>();
    public DbSet<QueueTicket> QueueTickets => Set<QueueTicket>();
    public DbSet<QueueNotification> Notifications => Set<QueueNotification>();
    public DbSet<AccessibilityPreference> AccessibilityPreferences => Set<AccessibilityPreference>();
    public DbSet<ExperimentTaskAttempt> ExperimentTaskAttempts => Set<ExperimentTaskAttempt>();
    public DbSet<UsabilityRating> UsabilityRatings => Set<UsabilityRating>();
    public DbSet<ResearchEvent> ResearchEvents => Set<ResearchEvent>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<QueueTicket>()
            .Property(ticket => ticket.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
        builder.Entity<QueueTicket>()
            .HasIndex(ticket => ticket.StudentId)
            .HasFilter("[Status] IN ('Waiting', 'Called')")
            .IsUnique();
        builder.Entity<QueueTicket>()
            .HasIndex(ticket => new { ticket.ServiceId, ticket.CreatedAtUtc });
        builder.Entity<QueueNotification>()
            .HasIndex(notification => new { notification.StudentId, notification.CreatedAtUtc });
        builder.Entity<AccessibilityPreference>()
            .HasIndex(preference => preference.StudentId)
            .IsUnique();
        builder.Entity<QueueServiceItem>()
            .HasIndex(service => service.Name)
            .IsUnique();
        builder.Entity<ExperimentTaskAttempt>()
            .HasIndex(attempt => new { attempt.ParticipantId, attempt.ResearchSessionId, attempt.StartedAtUtc });
        builder.Entity<UsabilityRating>()
            .HasIndex(rating => new { rating.ParticipantId, rating.ResearchSessionId, rating.SubmittedAtUtc });
        builder.Entity<ResearchEvent>()
            .HasIndex(researchEvent => new
            {
                researchEvent.ParticipantId,
                researchEvent.ResearchSessionId,
                researchEvent.OccurredAtUtc
            });
        builder.Entity<ResearchEvent>()
            .HasIndex(researchEvent => researchEvent.TaskAttemptId);
        builder.Entity<SurveyResponse>()
            .HasIndex(response => response.StudentId)
            .IsUnique();
    }
}

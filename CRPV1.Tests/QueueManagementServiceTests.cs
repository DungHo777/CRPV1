using CRPV1.Data;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRPV1.Tests;

public sealed class QueueManagementServiceTests
{
    [Fact]
    public async Task CreateTicket_AssignsNumberAndCalculatesWaitFromPeopleAhead()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Users.AddRange(
            new AppUser { Id = "student-1", UserName = "one@example.test", NormalizedUserName = "ONE@EXAMPLE.TEST" },
            new AppUser { Id = "student-2", UserName = "two@example.test", NormalizedUserName = "TWO@EXAMPLE.TEST" });
        var service = new QueueServiceItem
        {
            Name = "Academic Transcript",
            Description = "Transcript service",
            AverageServiceMinutes = 5,
            NumberPrefix = "A"
        };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        var queue = new QueueManagementService(db, new ConfigurationBuilder().Build());

        var first = await queue.CreateTicketAsync("student-1", service.Id);
        var second = await queue.CreateTicketAsync("student-2", service.Id);
        var summary = await queue.GetSnapshotAsync(second!);

        Assert.Equal("A001", first!.QueueNumber);
        Assert.Equal("A002", second!.QueueNumber);
        Assert.Equal(1, summary.PeopleBefore);
        Assert.Equal(5, summary.EstimatedWaitMinutes);
        Assert.Equal("A001", summary.CurrentNumber);
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task CreateTicket_PreventsAnotherActiveTicketForSameStudent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Users.Add(new AppUser { Id = "student-1", UserName = "one@example.test" });
        var service = new QueueServiceItem
        {
            Name = "Academic Transcript",
            Description = "Transcript service",
            AverageServiceMinutes = 5,
            NumberPrefix = "A"
        };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        var queue = new QueueManagementService(db, new ConfigurationBuilder().Build());

        Assert.NotNull(await queue.CreateTicketAsync("student-1", service.Id));
        Assert.Null(await queue.CreateTicketAsync("student-1", service.Id));
        Assert.Equal(1, await db.QueueTickets.CountAsync());
    }

    [Fact]
    public async Task CancelTicket_RequiresOwnershipAndUpdatesTicketAndNotification()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Users.AddRange(
            new AppUser { Id = "owner", UserName = "owner@example.test" },
            new AppUser { Id = "other", UserName = "other@example.test" });
        var service = new QueueServiceItem
        {
            Name = "Academic Transcript",
            Description = "Transcript service",
            AverageServiceMinutes = 5,
            NumberPrefix = "A"
        };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        var queue = new QueueManagementService(db, new ConfigurationBuilder().Build());
        var ticket = await queue.CreateTicketAsync("owner", service.Id);

        Assert.False(await queue.CancelTicketAsync(ticket!.Id, "other"));
        Assert.True(await queue.CancelTicketAsync(ticket.Id, "owner"));
        Assert.Equal(QueueStatus.Cancelled, (await db.QueueTickets.SingleAsync()).Status);
        Assert.Equal(2, await db.Notifications.CountAsync());
    }
}

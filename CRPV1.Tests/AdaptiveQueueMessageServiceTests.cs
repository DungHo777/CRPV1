using CRPV1.Models;
using CRPV1.Services;
using Microsoft.Extensions.Configuration;

namespace CRPV1.Tests;

public sealed class AdaptiveQueueMessageServiceTests
{
    [Theory]
    [InlineData(5, "Your queue is still far away.")]
    [InlineData(8, "Your queue is still far away.")]
    [InlineData(2, "Your turn is approaching. Please stay ready.")]
    [InlineData(3, "Your turn is approaching. Please stay ready.")]
    [InlineData(1, null)]
    [InlineData(4, null)]
    [InlineData(0, null)]
    public void CreatePresentation_AppliesConfiguredPositionRules(int peopleAhead, string? expectedMessage)
    {
        var service = CreateService();

        var presentation = service.CreatePresentation(CreateSnapshot(peopleAhead), null);

        Assert.Equal(expectedMessage, presentation.AdaptiveMessage);
        Assert.Equal(peopleAhead * 5, presentation.DisplayWaitMinutes);
    }

    [Fact]
    public void CreatePresentation_CalledTicketUsesConfiguredCounterMessage()
    {
        var service = CreateService(counterLabel: "Counter 3");
        var snapshot = CreateSnapshot(peopleAhead: 1, status: QueueStatus.Called);

        var presentation = service.CreatePresentation(snapshot, null);

        Assert.Equal("Your number has been called. Please go to Counter 3.", presentation.AdaptiveMessage);
        Assert.Equal("Counter 3", presentation.CounterLabel);
    }

    [Fact]
    public void CreatePresentation_CalledTicketDoesNotInventCounterAssignment()
    {
        var service = CreateService();
        var snapshot = CreateSnapshot(peopleAhead: 1, status: QueueStatus.Called);

        var presentation = service.CreatePresentation(snapshot, null);

        Assert.Contains("a specific counter has not been configured", presentation.AdaptiveMessage);
    }

    [Fact]
    public void CreatePresentation_ConfiguredDelayUpdatesWaitWithoutRepeatingPositionAlert()
    {
        var service = CreateService(delayMinutes: 7);
        var snapshot = CreateSnapshot(peopleAhead: 5) with
        {
            EstimatedWaitMinutes = 32,
            SimulatedDelayMinutes = 7
        };

        var presentation = service.CreatePresentation(snapshot, new AccessibilityPreference { VoiceAnnouncements = true });

        Assert.Equal(32, presentation.DisplayWaitMinutes);
        Assert.Equal(7, presentation.SimulatedDelayMinutes);
        Assert.Equal("The queue is delayed. Your estimated waiting time has been updated.", presentation.AdaptiveMessage);
        Assert.True(presentation.VoiceAnnouncements);
    }

    [Fact]
    public void CreatePresentation_CalledTicketAndQueueDelayIncludeBothRelevantUpdates()
    {
        var service = CreateService(counterLabel: "Counter 3");
        var snapshot = CreateSnapshot(peopleAhead: 1, status: QueueStatus.Called) with
        {
            EstimatedWaitMinutes = 7,
            SimulatedDelayMinutes = 7
        };

        var presentation = service.CreatePresentation(snapshot, null);

        Assert.Contains("Please go to Counter 3.", presentation.AdaptiveMessage);
        Assert.Contains("The queue is delayed.", presentation.AdaptiveMessage);
    }

    private static AdaptiveQueueMessageService CreateService(int delayMinutes = 0, string? counterLabel = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["QueueSimulation:DelayMinutes"] = delayMinutes.ToString(),
                ["QueueSimulation:CounterLabel"] = counterLabel
            })
            .Build();
        return new AdaptiveQueueMessageService(configuration);
    }

    private static QueueSnapshot CreateSnapshot(int peopleAhead, QueueStatus status = QueueStatus.Waiting)
    {
        var service = new QueueServiceItem
        {
            Id = 1,
            Name = "Academic Transcript",
            AverageServiceMinutes = 5,
            NumberPrefix = "A"
        };
        var ticket = new QueueTicket
        {
            Id = 1,
            StudentId = "student",
            ServiceId = service.Id,
            Service = service,
            QueueNumber = "A001",
            Status = status
        };
        return new QueueSnapshot(
            ticket,
            "Not announced",
            peopleAhead,
            peopleAhead * service.AverageServiceMinutes);
    }
}

namespace CRPV1.Models;

public sealed record QueueSnapshot(
    QueueTicket Ticket,
    string CurrentNumber,
    int PeopleBefore,
    int EstimatedWaitMinutes,
    int SimulatedDelayMinutes = 0);

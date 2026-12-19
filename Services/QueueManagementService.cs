using System.Data;
using CRPV1.Data;
using CRPV1.Models;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Services;

public sealed class QueueManagementService(ApplicationDbContext db, IConfiguration configuration)
{
    public async Task<QueueSnapshot?> GetActiveQueueAsync(string studentId)
    {
        var ticket = await db.QueueTickets
            .Include(item => item.Service)
            .Where(item => item.StudentId == studentId &&
                (item.Status == QueueStatus.Waiting || item.Status == QueueStatus.Called))
            .SingleOrDefaultAsync();

        return ticket is null ? null : await BuildSnapshotAsync(ticket);
    }

    public async Task<QueueSnapshot> GetSnapshotAsync(QueueTicket ticket)
    {
        var withService = ticket.Service ?? await db.Services.SingleAsync(service => service.Id == ticket.ServiceId);
        ticket.Service = withService;
        return await BuildSnapshotAsync(ticket);
    }

    public async Task<QueueTicket?> CreateTicketAsync(string studentId, int serviceId)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await db.QueueTickets.AnyAsync(ticket => ticket.StudentId == studentId &&
                (ticket.Status == QueueStatus.Waiting || ticket.Status == QueueStatus.Called)))
            {
                return null;
            }

            var service = await db.Services.SingleOrDefaultAsync(item => item.Id == serviceId && item.IsActive)
                ?? throw new InvalidOperationException("Dịch vụ đã chọn hiện không khả dụng.");
            var today = DateTime.UtcNow.Date;
            var lastNumber = await db.QueueTickets
                .Where(ticket => ticket.ServiceId == serviceId && ticket.CreatedAtUtc >= today &&
                    ticket.QueueNumber.StartsWith(service.NumberPrefix))
                .Select(ticket => ticket.QueueNumber)
                .ToListAsync();
            var nextSequence = lastNumber
                .Select(number => int.TryParse(number[service.NumberPrefix.Length..], out var value) ? value : 0)
                .DefaultIfEmpty()
                .Max() + 1;

            var ticket = new QueueTicket
            {
                StudentId = studentId,
                ServiceId = serviceId,
                QueueNumber = $"{service.NumberPrefix}{nextSequence:000}",
                Status = QueueStatus.Waiting,
                CreatedAtUtc = DateTime.UtcNow,
                Service = service
            };
            db.QueueTickets.Add(ticket);
            db.Notifications.Add(new QueueNotification
            {
                StudentId = studentId,
                Message = "Hàng đợi đã được cập nhật.",
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return ticket;
        }
        catch (DbUpdateException)
        {
            if (await HasActiveTicketAsync(studentId))
            {
                return null;
            }
            throw;
        }
    }

    public async Task<bool> CancelTicketAsync(int ticketId, string studentId)
    {
        var ticket = await db.QueueTickets.SingleOrDefaultAsync(item =>
            item.Id == ticketId && item.StudentId == studentId);
        if (ticket is null || (ticket.Status != QueueStatus.Waiting && ticket.Status != QueueStatus.Called))
        {
            return false;
        }

        ticket.Status = QueueStatus.Cancelled;
        db.Notifications.Add(new QueueNotification
        {
            StudentId = studentId,
            Message = "Trạng thái hàng đợi của bạn đã được cập nhật.",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }

    private async Task<bool> HasActiveTicketAsync(string studentId) =>
        await db.QueueTickets.AnyAsync(ticket => ticket.StudentId == studentId &&
            (ticket.Status == QueueStatus.Waiting || ticket.Status == QueueStatus.Called));

    private async Task<QueueSnapshot> BuildSnapshotAsync(QueueTicket ticket)
    {
        var activeTickets = await db.QueueTickets
            .Where(item => item.ServiceId == ticket.ServiceId &&
                (item.Status == QueueStatus.Waiting || item.Status == QueueStatus.Called))
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .Select(item => new { item.Id, item.QueueNumber, item.Status, item.CreatedAtUtc })
            .ToListAsync();

        var index = activeTickets.FindIndex(item => item.Id == ticket.Id);
        var peopleBefore = index < 0 ? 0 : index;
        var current = activeTickets.LastOrDefault(item => item.Status == QueueStatus.Called)?.QueueNumber
            ?? activeTickets.FirstOrDefault()?.QueueNumber
            ?? "Chưa thông báo";
        var simulatedDelayMinutes = Math.Clamp(
            configuration.GetValue<int>("QueueSimulation:DelayMinutes"),
            0,
            240);
        var estimatedWaitMinutes = peopleBefore * ticket.Service.AverageServiceMinutes + simulatedDelayMinutes;

        return new QueueSnapshot(
            ticket,
            current,
            peopleBefore,
            estimatedWaitMinutes,
            simulatedDelayMinutes);
    }
}

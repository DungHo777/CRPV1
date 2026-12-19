using CRPV1.Models;

namespace CRPV1.Services;

public sealed class AdaptiveQueueMessageService(IConfiguration configuration)
{
    public V2QueuePresentation CreatePresentation(
        QueueSnapshot snapshot,
        AccessibilityPreference? preference)
    {
        var simulatedDelayMinutes = snapshot.SimulatedDelayMinutes;
        var configuredCounter = configuration["QueueSimulation:CounterLabel"];
        var counterLabel = string.IsNullOrWhiteSpace(configuredCounter)
            ? "quầy dịch vụ (chưa cấu hình quầy cụ thể)"
            : configuredCounter.Trim();
        var isCalled = snapshot.Ticket.Status == QueueStatus.Called;
        var messages = new List<string>();

        if (isCalled)
        {
            messages.Add($"Số của bạn đã được gọi. Vui lòng đến {counterLabel}.");
        }
        if (simulatedDelayMinutes > 0)
        {
            messages.Add("Hàng đợi đang bị trì hoãn. Thời gian chờ dự kiến của bạn đã được cập nhật.");
        }
        if (messages.Count == 0)
        {
            if (snapshot.PeopleBefore >= 5)
            {
                messages.Add("Bạn vẫn còn khá xa trong hàng đợi.");
            }
            else if (snapshot.PeopleBefore is 2 or 3)
            {
                messages.Add("Bạn sắp đến lượt. Vui lòng sẵn sàng.");
            }
        }
        var message = messages.Count == 0 ? null : string.Join(" ", messages);

        return new V2QueuePresentation(
            snapshot,
            message,
            snapshot.EstimatedWaitMinutes,
            simulatedDelayMinutes,
            counterLabel,
            preference?.VoiceAnnouncements ?? false);
    }
}

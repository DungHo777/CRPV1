using System.Security.Claims;
using CRPV1.Data;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Controllers;

[Authorize]
[Route("V2")]
public sealed class V2Controller(
    ApplicationDbContext db,
    QueueManagementService queueService,
    AdaptiveQueueMessageService adaptiveMessages,
    ResearchEventLogger eventLogger) : Controller
{
    private static readonly string[] SystemTypeOptions =
    [
        "Xếp hàng bằng phiếu giấy tại trung tâm dịch vụ",
        "Hệ thống xếp hàng hoặc lấy số kỹ thuật số trên trang web",
        "Hệ thống xếp hàng hoặc đặt lịch hẹn trên ứng dụng di động",
        "Hệ thống đặt lịch hẹn trực tuyến",
        "Tôi chưa sử dụng loại nào trong số này"
    ];

    private static readonly string[] DifficultyOptions =
    [
        "Tìm số thứ tự của tôi",
        "Hiểu vị trí của tôi trong hàng đợi",
        "Hiểu thời gian chờ ước tính",
        "Nhận biết khi nào đến lượt của tôi",
        "Hiểu các thông báo của hệ thống",
        "Tìm chức năng tôi cần",
        "Đọc chữ hoặc nhận biết các nút",
        "Tôi chưa gặp khó khăn nào trong số này"
    ];

    private static readonly string[] SupportOptions =
    [
        "Thông tin về số thứ tự và trạng thái rõ ràng hơn",
        "Thông tin về thời gian chờ ước tính đơn giản hơn",
        "Thông báo cung cấp nhiều thông tin hơn",
        "Chữ lớn hơn",
        "Độ tương phản màu cao hơn",
        "Điều hướng bằng bàn phím",
        "Thông báo bằng giọng nói hoặc chuyển văn bản thành giọng nói",
        "Hướng dẫn và thông báo lỗi rõ ràng hơn",
        "Tôi không cần hỗ trợ thêm"
    ];

    [HttpGet("")]
    [HttpGet("Dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var studentId = CurrentStudentId;
        var snapshot = await queueService.GetActiveQueueAsync(studentId);
        var preference = await GetPreferenceAsync(studentId);
        return View(new V2DashboardViewModel
        {
            StudentName = User.Identity?.Name ?? "Student",
            ActiveQueue = snapshot is null ? null : adaptiveMessages.CreatePresentation(snapshot, preference)
        });
    }

    [HttpGet("Survey")]
    public async Task<IActionResult> Survey()
    {
        await eventLogger.RecordAsync(HttpContext, "V2", "survey_started");
        var response = await db.SurveyResponses.SingleOrDefaultAsync(item => item.StudentId == CurrentStudentId);
        return View("~/Views/Student/Survey.cshtml", response is null ? new SurveyViewModel() : ToSurveyViewModel(response));
    }

    [HttpPost("Survey"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Survey(SurveyViewModel model)
    {
        ValidateSurvey(ModelState, model);
        if (!ModelState.IsValid)
        {
            return View("~/Views/Student/Survey.cshtml", model);
        }

        var response = await db.SurveyResponses.SingleOrDefaultAsync(item => item.StudentId == CurrentStudentId);
        if (response is null)
        {
            response = new SurveyResponse { StudentId = CurrentStudentId };
            db.SurveyResponses.Add(response);
        }

        response.ConsentsToResearch = model.ConsentsToResearch!.Value;
        response.IsUniversityStudent = model.IsUniversityStudent!.Value;
        response.IsAtLeast18 = model.IsAtLeast18!.Value;
        response.AgeGroup = model.AgeGroup;
        response.OnlineUsageFrequency = model.OnlineUsageFrequency;
        response.QueueSystemUsageFrequency = model.QueueSystemUsageFrequency;
        response.PreviousSystemTypes = JoinSelections(model.PreviousSystemTypes, model.PreviousSystemOther);
        response.PreviousDifficulties = JoinSelections(model.PreviousDifficulties, model.PreviousDifficultiesOther);
        response.NeededSupports = JoinSelections(model.NeededSupports, model.NeededSupportsOther);
        response.TaskCompletionRating = model.TaskCompletionRating!.Value;
        response.QueueInformationRating = model.QueueInformationRating!.Value;
        response.WaitTimeRating = model.WaitTimeRating!.Value;
        response.SystemNotificationsRating = model.SystemNotificationsRating!.Value;
        response.ConfidenceRating = model.ConfidenceRating!.Value;
        response.ReadabilityRating = model.ReadabilityRating!.Value;
        response.SatisfactionRating = model.SatisfactionRating!.Value;
        response.TaskFitRating = model.TaskFitRating!.Value;
        response.DifficultiesDescription = model.DifficultiesDescription?.Trim();
        response.ImprovementSuggestions = model.ImprovementSuggestions?.Trim();
        response.SubmittedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(HttpContext, "V2", "survey_submitted", outcome: "submitted");

        TempData["Notice"] = "Câu trả lời khảo sát đã được lưu thành công.";
        return RedirectToAction(nameof(Survey));
    }

    [HttpGet("Services")]
    public async Task<IActionResult> Services()
    {
        var services = await db.Services
            .Where(service => service.IsActive)
            .OrderBy(service => service.Id)
            .ToListAsync();
        return View(services);
    }

    [HttpPost("JoinQueue"), ValidateAntiForgeryToken]
    public async Task<IActionResult> JoinQueue(int serviceId)
    {
        if (!await db.Services.AnyAsync(service => service.Id == serviceId && service.IsActive))
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_request", outcome: "service_unavailable");
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_requested", outcome: "service_unavailable");
            await eventLogger.RecordAsync(HttpContext, "V2", "validation_error", outcome: "service_unavailable");
            TempData["Error"] = "Dịch vụ này hiện không khả dụng. Hãy chọn một trong các dịch vụ được liệt kê bên dưới.";
            return RedirectToAction(nameof(Services));
        }

        var studentId = CurrentStudentId;
        var existing = await queueService.GetActiveQueueAsync(studentId);
        if (existing is not null)
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_request", outcome: "active_ticket_exists");
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_requested", outcome: "active_ticket_exists");
            await eventLogger.RecordAsync(HttpContext, "V2", "validation_error", outcome: "duplicate_ticket");
            TempData["Error"] = "Bạn đã có một phiếu xếp hàng đang hoạt động. Hãy xem hàng đợi hiện tại trước khi yêu cầu phiếu khác.";
            return RedirectToAction(nameof(MyQueue));
        }

        var selectedServiceName = await db.Services
            .Where(service => service.Id == serviceId)
            .Select(service => service.Name)
            .SingleAsync();

        if (!string.Equals(selectedServiceName, "Bảng điểm học tập", StringComparison.OrdinalIgnoreCase))
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "wrong_selection", taskKey: "queue-number", outcome: selectedServiceName);
        }

        var ticket = await queueService.CreateTicketAsync(studentId, serviceId);
        if (ticket is null)
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_request", outcome: "active_ticket_exists");
            await eventLogger.RecordAsync(HttpContext, "V2", "ticket_requested", outcome: "active_ticket_exists");
            await eventLogger.RecordAsync(HttpContext, "V2", "validation_error", outcome: "duplicate_ticket");
            TempData["Error"] = "Một phiếu đang hoạt động đã được tạo trong yêu cầu khác. Hãy xem hàng đợi hiện tại của bạn.";
            return RedirectToAction(nameof(MyQueue));
        }

        await eventLogger.RecordAsync(
            HttpContext, "V2", "service_selected", serviceName: ticket.Service.Name);
        await eventLogger.RecordAsync(
            HttpContext, "V2", "ticket_request", outcome: "created", serviceName: ticket.Service.Name);
        await eventLogger.RecordAsync(
            HttpContext, "V2", "ticket_requested", outcome: "created", serviceName: ticket.Service.Name);
        TempData["Notice"] = $"Đã tạo phiếu xếp hàng {ticket.QueueNumber} cho dịch vụ {ticket.Service.Name}.";
        return RedirectToAction(nameof(MyQueue));
    }

    [HttpGet("MyQueue")]
    public async Task<IActionResult> MyQueue()
    {
        var studentId = CurrentStudentId;
        var snapshot = await queueService.GetActiveQueueAsync(studentId);
        if (snapshot is not null)
        {
            await eventLogger.RecordAsync(
                HttpContext, "V2", "queue_information_viewed", serviceName: snapshot.Ticket.Service.Name);
            await eventLogger.RecordAsync(
                HttpContext, "V2", "queue_viewed", serviceName: snapshot.Ticket.Service.Name);
        }
        var preference = await GetPreferenceAsync(studentId);
        return View(snapshot is null ? null : adaptiveMessages.CreatePresentation(snapshot, preference));
    }

    [HttpPost("CancelQueue"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelQueue(int id)
    {
        if (!await queueService.CancelTicketAsync(id, CurrentStudentId))
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "navigation_error", outcome: "ticket_not_found");
            TempData["Error"] = "Không tìm thấy phiếu xếp hàng đang hoạt động. Hãy làm mới thông tin hàng đợi và thử lại.";
            return RedirectToAction(nameof(MyQueue));
        }

        TempData["Notice"] = "Phiếu xếp hàng của bạn đã được hủy.";
        await eventLogger.RecordAsync(HttpContext, "V2", "ticket_cancelled", outcome: "cancelled");
        return RedirectToAction(nameof(MyQueue));
    }

    [HttpGet("Notifications")]
    public async Task<IActionResult> Notifications()
    {
        var studentId = CurrentStudentId;
        var snapshot = await queueService.GetActiveQueueAsync(studentId);
        var preference = await GetPreferenceAsync(studentId);
        var history = await db.Notifications
            .Where(notification => notification.StudentId == studentId)
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .ToListAsync();
        foreach (var notification in history)
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "notification_displayed", outcome: notification.Id.ToString());
        }
        return View(new V2NotificationsViewModel
        {
            CurrentQueue = snapshot is null ? null : adaptiveMessages.CreatePresentation(snapshot, preference),
            History = history
        });
    }

    [HttpPost("MarkRead"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(item =>
            item.Id == id && item.StudentId == CurrentStudentId);
        if (notification is null)
        {
            return NotFound();
        }

        notification.ReadAtUtc ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(HttpContext, "V2", "notification_acknowledged", outcome: id.ToString());
        return RedirectToAction(nameof(Notifications));
    }

    [HttpPost("MarkAllRead"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await db.Notifications
            .Where(item => item.StudentId == CurrentStudentId && item.ReadAtUtc == null)
            .ToListAsync();
        foreach (var notification in unread)
        {
            notification.ReadAtUtc = DateTime.UtcNow;
            await eventLogger.RecordAsync(HttpContext, "V2", "notification_acknowledged", outcome: notification.Id.ToString());
        }
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Notifications));
    }

    [HttpGet("Accessibility")]
    public async Task<IActionResult> Accessibility()
    {
        var studentId = CurrentStudentId;
        var preference = await GetPreferenceAsync(studentId);
        return View(preference ?? new AccessibilityPreference { StudentId = studentId });
    }

    [HttpPost("Accessibility"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Accessibility(
        string textSize,
        bool highContrast,
        bool reduceMotion,
        bool voiceAnnouncements)
    {
        if (textSize is not ("Normal" or "Large" or "ExtraLarge"))
        {
            ModelState.AddModelError(nameof(textSize), "Hãy chọn cỡ chữ Bình thường, Lớn hoặc Rất lớn.");
        }
        if (!ModelState.IsValid)
        {
            await eventLogger.RecordAsync(HttpContext, "V2", "validation_error", taskKey: "accessibility", outcome: "invalid_form");
            ViewData["TextSize"] = textSize;
            return View(new AccessibilityPreference
            {
                StudentId = CurrentStudentId,
                TextSize = textSize,
                HighContrast = highContrast,
                ReduceMotion = reduceMotion,
                VoiceAnnouncements = voiceAnnouncements
            });
        }

        var preference = await GetPreferenceAsync(CurrentStudentId);
        if (preference is null)
        {
            preference = new AccessibilityPreference { StudentId = CurrentStudentId };
            db.AccessibilityPreferences.Add(preference);
        }
        preference.TextSize = textSize;
        preference.HighContrast = highContrast;
        preference.ReduceMotion = reduceMotion;
        preference.VoiceAnnouncements = voiceAnnouncements;
        await db.SaveChangesAsync();
        await eventLogger.RecordAsync(HttpContext, "V2", "accessibility_preference_saved", outcome: "saved");
        TempData["Notice"] = "Cài đặt khả năng truy cập V2 của bạn đã được lưu.";
        return RedirectToAction(nameof(Accessibility));
    }

    [HttpGet("History")]
    public async Task<IActionResult> History()
    {
        var tickets = await db.QueueTickets
            .Where(ticket => ticket.StudentId == CurrentStudentId)
            .Include(ticket => ticket.Service)
            .OrderByDescending(ticket => ticket.CreatedAtUtc)
            .ToListAsync();
        return View(tickets);
    }

    private string CurrentStudentId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private static void ValidateSurvey(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState, SurveyViewModel model)
    {
        if (model.ConsentsToResearch != true)
        {
            modelState.AddModelError(nameof(model.ConsentsToResearch), "Bạn cần đồng ý tham gia nghiên cứu để tiếp tục.");
        }
        if (model.IsUniversityStudent != true)
        {
            modelState.AddModelError(nameof(model.IsUniversityStudent), "Khảo sát này dành cho sinh viên đại học.");
        }
        if (model.IsAtLeast18 != true)
        {
            modelState.AddModelError(nameof(model.IsAtLeast18), "Bạn phải đủ 18 tuổi để tham gia khảo sát.");
        }

        RequireChoice(modelState, nameof(model.AgeGroup), model.AgeGroup, ["21–23", "24 trở lên", "Không muốn trả lời"]);
        RequireChoice(modelState, nameof(model.OnlineUsageFrequency), model.OnlineUsageFrequency,
            ["Nhiều lần mỗi ngày", "Khoảng một lần mỗi ngày", "Nhiều lần mỗi tuần", "Khoảng một lần mỗi tuần", "Ít hơn một lần mỗi tuần"]);
        RequireChoice(modelState, nameof(model.QueueSystemUsageFrequency), model.QueueSystemUsageFrequency,
            ["Chưa bao giờ", "Một hoặc hai lần", "Vài lần mỗi năm", "Khoảng một lần mỗi tháng", "Hằng tuần hoặc thường xuyên hơn"]);
        ValidateSelections(modelState, nameof(model.PreviousSystemTypes), model.PreviousSystemTypes, model.PreviousSystemOther, SystemTypeOptions, 5);
        ValidateSelections(modelState, nameof(model.PreviousDifficulties), model.PreviousDifficulties, model.PreviousDifficultiesOther, DifficultyOptions, 8);
        ValidateSelections(modelState, nameof(model.NeededSupports), model.NeededSupports, model.NeededSupportsOther, SupportOptions, 3);

        RequireRating(modelState, nameof(model.TaskCompletionRating), model.TaskCompletionRating);
        RequireRating(modelState, nameof(model.QueueInformationRating), model.QueueInformationRating);
        RequireRating(modelState, nameof(model.WaitTimeRating), model.WaitTimeRating);
        RequireRating(modelState, nameof(model.SystemNotificationsRating), model.SystemNotificationsRating);
        RequireRating(modelState, nameof(model.ConfidenceRating), model.ConfidenceRating);
        RequireRating(modelState, nameof(model.ReadabilityRating), model.ReadabilityRating);
        RequireRating(modelState, nameof(model.SatisfactionRating), model.SatisfactionRating);
        RequireRating(modelState, nameof(model.TaskFitRating), model.TaskFitRating);
    }

    private static void RequireChoice(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState, string key, string? value, string[] allowed)
    {
        if (string.IsNullOrWhiteSpace(value) || !allowed.Contains(value, StringComparer.Ordinal))
        {
            modelState.AddModelError(key, "Hãy chọn một phương án.");
        }
    }

    private static void ValidateSelections(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState, string key, List<string>? selected, string? other, string[] allowed, int max)
    {
        selected ??= [];
        if ((selected.Count == 0 && string.IsNullOrWhiteSpace(other)) || selected.Any(value => !allowed.Contains(value, StringComparer.Ordinal)))
        {
            modelState.AddModelError(key, "Hãy chọn ít nhất một phương án hợp lệ.");
        }
        if (selected.Count > max)
        {
            modelState.AddModelError(key, $"Bạn chỉ được chọn tối đa {max} phương án.");
        }
    }

    private static void RequireRating(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState, string key, int? value)
    {
        if (value is null or < 1 or > 5)
        {
            modelState.AddModelError(key, "Hãy chọn mức đánh giá từ 1 đến 5.");
        }
    }

    private static string? JoinSelections(IEnumerable<string> selections, string? other)
    {
        var values = selections.Where(value => !string.IsNullOrWhiteSpace(value)).ToList();
        if (!string.IsNullOrWhiteSpace(other))
        {
            values.Add($"Khác: {other.Trim()}");
        }
        return values.Count == 0 ? null : string.Join("; ", values);
    }

    private static SurveyViewModel ToSurveyViewModel(SurveyResponse response) => new()
    {
        ConsentsToResearch = response.ConsentsToResearch,
        IsUniversityStudent = response.IsUniversityStudent,
        IsAtLeast18 = response.IsAtLeast18,
        AgeGroup = response.AgeGroup,
        OnlineUsageFrequency = response.OnlineUsageFrequency,
        QueueSystemUsageFrequency = response.QueueSystemUsageFrequency,
        PreviousSystemTypes = SplitSelections(response.PreviousSystemTypes),
        PreviousDifficulties = SplitSelections(response.PreviousDifficulties),
        NeededSupports = SplitSelections(response.NeededSupports),
        TaskCompletionRating = response.TaskCompletionRating,
        QueueInformationRating = response.QueueInformationRating,
        WaitTimeRating = response.WaitTimeRating,
        SystemNotificationsRating = response.SystemNotificationsRating,
        ConfidenceRating = response.ConfidenceRating,
        ReadabilityRating = response.ReadabilityRating,
        SatisfactionRating = response.SatisfactionRating,
        TaskFitRating = response.TaskFitRating,
        DifficultiesDescription = response.DifficultiesDescription,
        ImprovementSuggestions = response.ImprovementSuggestions
    };

    private static List<string> SplitSelections(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split("; ", StringSplitOptions.RemoveEmptyEntries)
                .Where(item => !item.StartsWith("Khác: ", StringComparison.Ordinal))
                .ToList();

    private Task<AccessibilityPreference?> GetPreferenceAsync(string studentId) =>
        db.AccessibilityPreferences.SingleOrDefaultAsync(item => item.StudentId == studentId);
}

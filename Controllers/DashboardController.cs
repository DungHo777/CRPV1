using System.Security.Claims;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRPV1.Controllers;

[Authorize]
public sealed class DashboardController(QueueManagementService queueService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(new DashboardViewModel
        {
            StudentName = User.Identity?.Name ?? "Student",
            ActiveQueue = await queueService.GetActiveQueueAsync(userId)
        });
    }
}

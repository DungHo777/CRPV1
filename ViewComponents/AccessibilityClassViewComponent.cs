using System.Security.Claims;
using CRPV1.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.ViewComponents;

public sealed class AccessibilityClassViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(bool v2 = false)
    {
        var studentId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (studentId is null)
        {
            return Content(string.Empty);
        }

        var preference = await db.AccessibilityPreferences
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.StudentId == studentId);
        var classes = new List<string>();
        if (preference?.TextSize == "Large")
        {
            classes.Add("large-text");
        }
        if (v2 && preference?.TextSize == "ExtraLarge")
        {
            classes.Add("extra-large-text");
        }
        if (preference?.ReduceMotion == true)
        {
            classes.Add("reduce-motion");
        }
        if (v2 && preference?.HighContrast == true)
        {
            classes.Add("high-contrast");
        }
        return Content(string.Join(' ', classes));
    }
}

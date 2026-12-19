using CRPV1.Data;
using CRPV1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CRPV1.Controllers;

public sealed class AccountController(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    ApplicationDbContext db) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StudentAccess(StudentAccessViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng nhập số báo danh hợp lệ (3–30 ký tự).";
            return RedirectToAction("Index", "Home");
        }

        var studentNumber = model.StudentNumber.Trim();
        if (studentNumber == AppSeed.AdminNumber)
        {
            TempData["Error"] = "Số báo danh này dành cho khu vực quản trị. Vui lòng dùng biểu mẫu đăng nhập admin.";
            return RedirectToAction("Index", "Home");
        }

        var user = await userManager.FindByNameAsync(studentNumber);
        if (user is null)
        {
            user = new AppUser
            {
                UserName = studentNumber,
                Email = $"{studentNumber}@student.local",
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(user, $"{Guid.NewGuid():N}Aa1!");
            if (!createResult.Succeeded)
            {
                TempData["Error"] = "Không thể tạo phiên sinh viên. Vui lòng kiểm tra lại số báo danh.";
                return RedirectToAction("Index", "Home");
            }

            await db.AccessibilityPreferences.AddAsync(new AccessibilityPreference { StudentId = user.Id });
            await db.SaveChangesAsync();
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AdminAccess(AdminAccessViewModel model)
    {
        if (!ModelState.IsValid || model.AdminNumber.Trim() != AppSeed.AdminNumber)
        {
            TempData["Error"] = "Số báo danh admin không hợp lệ.";
            return RedirectToAction("Index", "Home");
        }

        var admin = await userManager.FindByNameAsync(AppSeed.AdminNumber);
        if (admin is null || !await userManager.IsInRoleAsync(admin, "Admin"))
        {
            TempData["Error"] = "Tài khoản admin chưa được cấu hình.";
            return RedirectToAction("Index", "Home");
        }

        await signInManager.SignInAsync(admin, isPersistent: false);
        return RedirectToAction("Index", "Admin");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }
}

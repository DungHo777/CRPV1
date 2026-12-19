using CRPV1.Models;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Data;

public static class AppSeed
{
    public const string AdminNumber = "999999";

    public static async Task SeedServicesAsync(ApplicationDbContext db)
    {
        var seedServices = new[]
        {
            new { Name = "Bảng điểm học tập", Description = "Yêu cầu hoặc nhận bảng điểm học tập chính thức.", AverageServiceMinutes = 5, NumberPrefix = "A" },
            new { Name = "Giấy xác nhận sinh viên", Description = "Yêu cầu xác nhận tình trạng sinh viên và các giấy tờ khác của trường.", AverageServiceMinutes = 5, NumberPrefix = "C" },
            new { Name = "Hỗ trợ thẻ sinh viên", Description = "Nhận hỗ trợ về thẻ định danh sinh viên.", AverageServiceMinutes = 7, NumberPrefix = "I" },
            new { Name = "Hỗ trợ học phí", Description = "Hỏi về thanh toán học phí và các hỗ trợ liên quan dành cho sinh viên.", AverageServiceMinutes = 10, NumberPrefix = "T" },
            new { Name = "Tư vấn học tập", Description = "Trao đổi về kế hoạch học tập và các câu hỏi tư vấn.", AverageServiceMinutes = 15, NumberPrefix = "D" }
        };

        foreach (var seedService in seedServices)
        {
            var service = await db.Services.SingleOrDefaultAsync(item => item.NumberPrefix == seedService.NumberPrefix);
            if (service is null)
            {
                db.Services.Add(new QueueServiceItem
                {
                    Name = seedService.Name,
                    Description = seedService.Description,
                    AverageServiceMinutes = seedService.AverageServiceMinutes,
                    NumberPrefix = seedService.NumberPrefix
                });
            }
            else
            {
                service.Name = seedService.Name;
                service.Description = seedService.Description;
                service.AverageServiceMinutes = seedService.AverageServiceMinutes;
            }
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<AppUser>>();

        string[] roles = ["Researcher", "Admin", "Student"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new Microsoft.AspNetCore.Identity.IdentityRole(role));
            }
        }

        var researcherEmail = "researcher@crp.local";
        var researcherUser = await userManager.FindByEmailAsync(researcherEmail);
        if (researcherUser is null)
        {
            researcherUser = new AppUser
            {
                UserName = researcherEmail,
                Email = researcherEmail,
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(researcherUser, "Researcher123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(researcherUser, "Researcher");
                await userManager.AddToRoleAsync(researcherUser, "Admin");
            }
        }

        var adminEmail = "admin@crp.local";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser is null)
        {
            adminUser = new AppUser
            {
                UserName = AdminNumber,
                Email = adminEmail,
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(adminUser, "Admin999999!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Admin");
            }
        }
        else if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            await userManager.AddToRoleAsync(adminUser, "Admin");
        }
    }
}

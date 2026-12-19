using CRPV1.Data;
using CRPV1.Models;
using CRPV1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Bắt buộc phải có chuỗi kết nối DefaultConnection.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Home/Index";
    options.AccessDeniedPath = "/Home/Index";
});
builder.Services.AddScoped<QueueManagementService>();
builder.Services.AddSingleton<AdaptiveQueueMessageService>();
builder.Services.AddSingleton<ResearchSessionService>();
builder.Services.AddScoped<ResearchEventLogger>();
builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await BaselineEnsureCreatedDatabaseAsync(db);
    await db.Database.MigrateAsync();
    await AppSeed.SeedServicesAsync(db);
    await AppSeed.SeedRolesAndUsersAsync(scope.ServiceProvider);
}

app.MapControllerRoute(
    name: "v2",
    pattern: "V2/{action=Dashboard}/{id?}",
    defaults: new { controller = "V2" });
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static async Task BaselineEnsureCreatedDatabaseAsync(ApplicationDbContext db)
{
    if (!await db.Database.CanConnectAsync())
    {
        return;
    }

    var hasUsersTable = await db.Database
        .SqlQueryRaw<int>("SELECT CAST(CASE WHEN OBJECT_ID('dbo.AspNetUsers', 'U') IS NULL THEN 0 ELSE 1 END AS int) AS [Value]")
        .SingleAsync() == 1;
    if (!hasUsersTable)
    {
        return;
    }

    var hasCoreTables = await db.Database
        .SqlQueryRaw<int>("""
            SELECT CAST(CASE WHEN
                OBJECT_ID('dbo.QueueTickets', 'U') IS NOT NULL AND
                OBJECT_ID('dbo.Services', 'U') IS NOT NULL AND
                OBJECT_ID('dbo.Notifications', 'U') IS NOT NULL AND
                OBJECT_ID('dbo.AccessibilityPreferences', 'U') IS NOT NULL AND
                OBJECT_ID('dbo.ExperimentTaskAttempts', 'U') IS NOT NULL AND
                OBJECT_ID('dbo.UsabilityRatings', 'U') IS NOT NULL
            THEN 1 ELSE 0 END AS int) AS [Value]
            """)
        .SingleAsync() == 1;
    if (!hasCoreTables)
    {
        throw new InvalidOperationException(
            "Cơ sở dữ liệu hiện có chứa schema V1 chưa hoàn chỉnh. Hãy sao lưu và áp dụng mốc migration đã được ghi trong tài liệu trước khi khởi động ứng dụng.");
    }

    await db.Database.ExecuteSqlRawAsync("""
        IF COL_LENGTH('dbo.AccessibilityPreferences', 'HighContrast') IS NULL
            ALTER TABLE dbo.AccessibilityPreferences ADD HighContrast bit NOT NULL CONSTRAINT DF_AccessibilityPreferences_HighContrast DEFAULT(0);
        IF COL_LENGTH('dbo.AccessibilityPreferences', 'VoiceAnnouncements') IS NULL
            ALTER TABLE dbo.AccessibilityPreferences ADD VoiceAnnouncements bit NOT NULL CONSTRAINT DF_AccessibilityPreferences_VoiceAnnouncements DEFAULT(0);
        IF COL_LENGTH('dbo.ExperimentTaskAttempts', 'InterfaceVersion') IS NULL
            ALTER TABLE dbo.ExperimentTaskAttempts ADD InterfaceVersion nvarchar(2) NOT NULL CONSTRAINT DF_ExperimentTaskAttempts_InterfaceVersion DEFAULT('V1');
        IF COL_LENGTH('dbo.UsabilityRatings', 'InterfaceVersion') IS NULL
            ALTER TABLE dbo.UsabilityRatings ADD InterfaceVersion nvarchar(2) NOT NULL CONSTRAINT DF_UsabilityRatings_InterfaceVersion DEFAULT('V1');
        IF COL_LENGTH('dbo.ExperimentTaskAttempts', 'ParticipantId') < 900
            ALTER TABLE dbo.ExperimentTaskAttempts ALTER COLUMN ParticipantId nvarchar(450) NOT NULL;
        IF COL_LENGTH('dbo.ResearchEvents', 'ParticipantId') < 900
            ALTER TABLE dbo.ResearchEvents ALTER COLUMN ParticipantId nvarchar(450) NOT NULL;
        IF COL_LENGTH('dbo.UsabilityRatings', 'ParticipantId') < 900
            ALTER TABLE dbo.UsabilityRatings ALTER COLUMN ParticipantId nvarchar(450) NOT NULL;
        """);

    await db.Database.ExecuteSqlRawAsync("""
        IF OBJECT_ID('dbo.__EFMigrationsHistory', 'U') IS NULL
        BEGIN
            CREATE TABLE dbo.__EFMigrationsHistory
            (
                MigrationId nvarchar(150) NOT NULL CONSTRAINT PK___EFMigrationsHistory PRIMARY KEY,
                ProductVersion nvarchar(32) NOT NULL
            );
        END;

        IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = '20261016081442_InitialCreate')
        BEGIN
            INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
            VALUES ('20261016081442_InitialCreate', '8.0.22');
        END;
        """);
}

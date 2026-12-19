using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.Playwright;

namespace CRPV1.BrowserTests;

public sealed class V2BrowserTests : IAsyncLifetime
{
    private readonly string databaseName = $"CRPV1Browser_{Guid.NewGuid():N}";
    private readonly string projectRoot = FindProjectRoot();
    private Process? application;
    private IPlaywright? playwright;
    private IBrowser? browser;
    private string baseUrl = "";
    private readonly StringBuilder applicationOutput = new();

    public async Task InitializeAsync()
    {
        var port = GetAvailablePort();
        baseUrl = $"http://127.0.0.1:{port}";
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = projectRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("--no-build");
        startInfo.ArgumentList.Add("--no-launch-profile");
        startInfo.ArgumentList.Add("--project");
        startInfo.ArgumentList.Add(Path.Combine(projectRoot, "CRPV1.csproj"));
        startInfo.Environment["ASPNETCORE_URLS"] = baseUrl;
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = connectionString;
        startInfo.Environment["QueueSimulation__DelayMinutes"] = "7";

        application = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the web application.");
        application.OutputDataReceived += (_, args) => AppendOutput(args.Data);
        application.ErrorDataReceived += (_, args) => AppendOutput(args.Data);
        application.BeginOutputReadLine();
        application.BeginErrorReadLine();

        using var client = new HttpClient();
        var ready = false;
        for (var attempt = 0; attempt < 60 && !application.HasExited; attempt++)
        {
            try
            {
                using var response = await client.GetAsync(baseUrl);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    ready = true;
                    break;
                }
            }
            catch (HttpRequestException)
            {
                await Task.Delay(500);
            }
        }
        if (!ready)
        {
            throw new InvalidOperationException($"Web application did not start. Output:\n{ReadOutput()}");
        }

        playwright = await Playwright.CreateAsync();
        browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (browser is not null)
        {
            await browser.CloseAsync();
        }
        playwright?.Dispose();

        if (application is { HasExited: false })
        {
            application.Kill(entireProcessTree: true);
            await application.WaitForExitAsync();
        }
        application?.Dispose();

        await DropTestDatabaseAsync();
    }

    [Fact]
    public async Task StudentCanCompleteV2QueueAndAccessibilityFlowWithPseudonymousResearchExport()
    {
        var context = await browser!.NewContextAsync(new BrowserNewContextOptions { AcceptDownloads = true });
        await context.AddInitScriptAsync("""
            (() => {
                window.__spokenQueueMessages = [];
                if ("speechSynthesis" in window) {
                    window.speechSynthesis.speak = utterance => window.__spokenQueueMessages.push(utterance.text);
                }
            })();
            """);
        var page = await context.NewPageAsync();
        var studentNumber = $"SV{Guid.NewGuid():N}"[..12];

        await page.GotoAsync($"{baseUrl}/V2/Dashboard");
        Assert.Contains("/Home/Index", page.Url);
        await page.GetByLabel("Nhập số báo danh sinh viên").FillAsync(studentNumber);
        await page.GetByRole(AriaRole.Button, new() { Name = "Vào hệ thống" }).ClickAsync();
        await page.WaitForURLAsync("**/V2/Dashboard");

        await page.GotoAsync($"{baseUrl}/V2/Accessibility");
        await page.GetByLabel("Extra Large").CheckAsync();
        await page.GetByLabel("High-contrast mode").CheckAsync();
        await page.GetByLabel("Read queue updates aloud when supported").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save accessibility settings" }).ClickAsync();
        var v2Classes = await page.Locator("html").GetAttributeAsync("class") ?? "";
        Assert.True(
            v2Classes.Contains("extra-large-text", StringComparison.Ordinal),
            $"Expected Extra Large setting; html classes were '{v2Classes}'. Page: {await page.Locator("body").InnerTextAsync()}");
        Assert.True(
            v2Classes.Contains("high-contrast", StringComparison.Ordinal),
            $"Expected high contrast setting; html classes were '{v2Classes}'.");
        var highContrastBackground = await page.Locator("html").EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        Assert.Equal("rgb(255, 255, 255)", highContrastBackground);

        await page.GotoAsync($"{baseUrl}/Dashboard");
        var v1Classes = await page.Locator("html").GetAttributeAsync("class") ?? "";
        Assert.DoesNotContain("extra-large-text", v1Classes);
        Assert.DoesNotContain("high-contrast", v1Classes);
        await page.Keyboard.PressAsync("Tab");
        var visibleFocus = await page.EvaluateAsync<bool>("() => document.activeElement.matches(':focus-visible')");
        Assert.True(visibleFocus);

        await page.GotoAsync($"{baseUrl}/V2/Services");
        var createTicketResponseTask = page.WaitForResponseAsync(response =>
            response.Url.Contains("/V2/JoinQueue", StringComparison.Ordinal) &&
            response.Request.Method == "POST");
        await page.GetByRole(AriaRole.Button, new() { Name = "Join queue for Academic Transcript" }).ClickAsync();
        var createTicketResponse = await createTicketResponseTask;
        var responseHeaders = await createTicketResponse.AllHeadersAsync();
        Assert.Contains("httponly", responseHeaders["set-cookie"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", responseHeaders["set-cookie"], StringComparison.OrdinalIgnoreCase);
        await page.GetByRole(AriaRole.Heading, new() { Name = "A001" }).WaitForAsync();
        Assert.Contains("About 7 minutes", await page.Locator("body").InnerTextAsync());
        Assert.Contains("The queue is delayed. Your estimated waiting time has been updated.",
            await page.Locator(".v2-announcement").InnerTextAsync());
        var spokenMessage = await page.EvaluateAsync<string[]>("() => window.__spokenQueueMessages");
        Assert.Contains(spokenMessage, message => message.Contains("queue is delayed", StringComparison.OrdinalIgnoreCase));

        await page.GotoAsync($"{baseUrl}/V2/Services");
        await page.GetByRole(AriaRole.Button, new() { Name = "Join queue for Student Certificate" }).ClickAsync();
        Assert.Contains("already have an active queue ticket", await page.Locator("body").InnerTextAsync());
        await page.GetByRole(AriaRole.Heading, new() { Name = "A001" }).WaitForAsync();

        await page.GotoAsync($"{baseUrl}/Experiment/Tasks?version=V1");
        var v1TaskTitles = await page.Locator("ol.list-group > li strong").AllTextContentsAsync();
        await page.GotoAsync($"{baseUrl}/Experiment/Tasks?version=V2");
        var taskTitles = await page.Locator("ol.list-group > li strong").AllTextContentsAsync();
        Assert.Equal(v1TaskTitles, taskTitles);
        Assert.Equal(5, taskTitles.Count);
        await page.GetByRole(AriaRole.Button, new() { Name = "Start task" }).First.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Record observed task error" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Complete task" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Research Tasks — V2" }).WaitForAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Submit a post-interaction usability rating" }).ClickAsync();
        await page.GetByLabel("Overall usability rating (1 = very poor, 5 = very good)").SelectOptionAsync("5");
        await page.GetByRole(AriaRole.Button, new() { Name = "Submit rating" }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new() { Name = "Research Tasks — V2" }).WaitForAsync();

        var downloadTask = page.WaitForDownloadAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Download pseudonymous research data for this browser session (CSV)" }).ClickAsync();
        var download = await downloadTask;
        var csvPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.csv");
        try
        {
            await download.SaveAsAsync(csvPath);
            var csv = await File.ReadAllTextAsync(csvPath);
            Assert.Contains("participant_id,research_session_id,interface_version", csv);
            Assert.Contains("V2", csv);
            Assert.Contains("task_started", csv);
            Assert.Contains("task_error", csv);
            Assert.Contains("task_completed", csv);
            Assert.Contains("usability_rating_submitted", csv);
            Assert.Contains("rating", csv);
            Assert.DoesNotContain(email, csv, StringComparison.OrdinalIgnoreCase);
            await AssertPersistedResearchRecordsHaveNoStudentIdAsync();
        }

        finally
        {
            if (File.Exists(csvPath))
            {
                File.Delete(csvPath);
            }
        }

        await context.CloseAsync();
    }

    private async Task AssertPersistedResearchRecordsHaveNoStudentIdAsync()
    {
        await using var connection = new SqlConnection(
            $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM dbo.ExperimentTaskAttempts
                 WHERE StudentId IS NOT NULL OR LEN(ParticipantId) <> 32 OR LEN(ResearchSessionId) <> 32) +
                (SELECT COUNT(*) FROM dbo.UsabilityRatings
                 WHERE StudentId IS NOT NULL OR LEN(ParticipantId) <> 32 OR LEN(ResearchSessionId) <> 32) +
                (SELECT COUNT(*) FROM dbo.ResearchEvents
                 WHERE LEN(ParticipantId) <> 32 OR LEN(ResearchSessionId) <> 32);
            """;
        var invalidRecords = (int)(await command.ExecuteScalarAsync() ?? -1);
        Assert.Equal(0, invalidRecords);
    }

    private void AppendOutput(string? line)
    {
        if (line is null)
        {
            return;
        }
        lock (applicationOutput)
        {
            applicationOutput.AppendLine(line);
        }
    }

    private string ReadOutput()
    {
        lock (applicationOutput)
        {
            return applicationOutput.ToString();
        }
    }

    private async Task DropTestDatabaseAsync()
    {
        if (application is null)
        {
            return;
        }

        await using var connection = new SqlConnection(
            "Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(N'{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        await command.ExecuteNonQueryAsync();
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string FindProjectRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CRPV1.csproj")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate CRPV1.csproj for browser test startup.");
    }
}

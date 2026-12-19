using System.Net;
using System.IO.Compression;
using System.Text;
using CRPV1.Data;
using CRPV1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRPV1.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AdminController(ApplicationDbContext db, IWebHostEnvironment environment) : Controller
{
    private string ExportDirectory => Path.Combine(environment.ContentRootPath, "App_Data", "SurveyExports");

    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> ExportSurveys()
    {
        var responses = await db.SurveyResponses
            .AsNoTracking()
            .Join(
                db.Users.AsNoTracking(),
                response => response.StudentId,
                user => user.Id,
                (response, user) => new
                {
                    Response = response,
                    StudentNumber = user.UserName ?? response.StudentId
                })
            .OrderBy(item => item.Response.Id)
            .ToListAsync();

        var columns = new[]
        {
            "ID", "Mã sinh viên", "Thời gian gửi (UTC)", "Câu hỏi", "Câu trả lời"
        };

        var rows = new List<string[]>(responses.Count * 19 + 1)
        {
            columns
        };

        foreach (var item in responses)
        {
            var response = item.Response;
            var id = response.Id.ToString();
            var submittedAt = response.SubmittedAtUtc.ToString("yyyy-MM-dd HH:mm:ss");
            var answers = new[]
            {
                new[] { "Câu 1. Bạn đã đọc các thông tin ở trên và đồng ý tham gia nghiên cứu này chứ?", YesNo(response.ConsentsToResearch) },
                new[] { "Câu 2. Bạn hiện có đang là sinh viên đại học không?", YesNo(response.IsUniversityStudent) },
                new[] { "Câu 3a. Bạn đã đủ 18 tuổi tại thời điểm tham gia nghiên cứu chưa?", YesNo(response.IsAtLeast18) },
                new[] { "Câu 3b. Nhóm tuổi của bạn là gì?", response.AgeGroup },
                new[] { "Câu 4. Bạn thường sử dụng trang web hoặc dịch vụ trực tuyến cho việc học hoặc các công việc hằng ngày với tần suất như thế nào?", response.OnlineUsageFrequency },
                new[] { "Câu 5. Trước nghiên cứu này, bạn đã sử dụng hệ thống xếp hàng kỹ thuật số, đặt lịch hẹn hoặc đặt vé với tần suất như thế nào?", response.QueueSystemUsageFrequency },
                new[] { "Câu 6. Trước nghiên cứu này, bạn đã sử dụng những loại hệ thống xếp hàng hoặc đặt lịch hẹn nào? (Chọn tất cả mục phù hợp.)", response.PreviousSystemTypes ?? "" },
                new[] { "Câu 7. Trước nghiên cứu này, bạn đã gặp những khó khăn nào khi sử dụng hệ thống xếp hàng hoặc đặt lịch hẹn? (Chọn tất cả mục phù hợp.)", response.PreviousDifficulties ?? "" },
                new[] { "Câu 8. Loại hỗ trợ nào sẽ giúp bạn sử dụng hệ thống hàng đợi kỹ thuật số? (Chọn tối đa ba mục.)", response.NeededSupports ?? "" },
                new[] { "Câu 9. Tôi có thể hoàn thành các nhiệm vụ được giao mà không gặp khó khăn.", response.TaskCompletionRating.ToString() },
                new[] { "Câu 10. Thông tin hàng đợi tôi cần rất dễ tìm.", response.QueueInformationRating.ToString() },
                new[] { "Câu 11. Thời gian chờ ước tính rất dễ hiểu.", response.WaitTimeRating.ToString() },
                new[] { "Câu 12. Các thông báo của hệ thống rất dễ hiểu.", response.SystemNotificationsRating.ToString() },
                new[] { "Câu 13. Tôi cảm thấy tự tin khi xác định thời điểm mình nên đến quầy phục vụ.", response.ConfidenceRating.ToString() },
                new[] { "Câu 14. Tôi có thể đọc và nhận biết rõ các thông tin, nhãn và nút điều khiển cần thiết để hoàn thành nhiệm vụ trên giao diện này.", response.ReadabilityRating.ToString() },
                new[] { "Câu 15. Nhìn chung, bạn hài lòng đến mức nào với phiên bản giao diện hàng đợi này?", response.SatisfactionRating.ToString() },
                new[] { "Câu 16. Phiên bản này phù hợp đến mức nào để hoàn thành năm nhiệm vụ hàng đợi của sinh viên?", response.TaskFitRating.ToString() },
                new[] { "Câu 17. Điều gì (nếu có) gây khó khăn hoặc nhầm lẫn khi bạn sử dụng phiên bản này? Vui lòng mô tả nhiệm vụ hoặc màn hình và nguyên nhân gây ra khó khăn.", response.DifficultiesDescription ?? "" },
                new[] { "Câu 18. Thay đổi nào (nếu có) sẽ giúp phiên bản này dễ sử dụng hơn cho các nhiệm vụ hàng đợi của sinh viên? Vui lòng giải thích đề xuất của bạn.", response.ImprovementSuggestions ?? "" }
            };

            rows.AddRange(answers.Select(answer => new[]
            {
                id, item.StudentNumber, submittedAt, answer[0], answer[1]
            }));
        }

        var workbook = CreateWorkbook(rows);
        Directory.CreateDirectory(ExportDirectory);
        var fileName = $"survey-responses-{DateTime.UtcNow:yyyyMMddHHmmssfff}.xlsx";
        await System.IO.File.WriteAllBytesAsync(Path.Combine(ExportDirectory, fileName), workbook);

        return File(workbook, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpGet]
    public IActionResult SurveyExports()
    {
        Directory.CreateDirectory(ExportDirectory);
        var files = Directory.EnumerateFiles(ExportDirectory, "survey-responses-*.xlsx")
            .Select(path => new SurveyExportFileViewModel
            {
                FileName = Path.GetFileName(path),
                CreatedAtUtc = System.IO.File.GetCreationTimeUtc(path),
                SizeBytes = new FileInfo(path).Length
            })
            .OrderByDescending(file => file.CreatedAtUtc)
            .ToList();

        return View(files);
    }

    [HttpGet]
    public IActionResult DownloadSurveyExport(string fileName)
    {
        var path = GetExportPath(fileName);
        return path is null || !System.IO.File.Exists(path)
            ? NotFound()
            : PhysicalFile(path, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Path.GetFileName(path));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DeleteSurveyExport(string fileName)
    {
        var path = GetExportPath(fileName);
        if (path is not null && System.IO.File.Exists(path))
        {
            System.IO.File.Delete(path);
            TempData["Notice"] = "Đã xóa file Excel survey.";
        }

        return RedirectToAction(nameof(SurveyExports));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearResearchData()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var deletedEvents = await db.ResearchEvents.ExecuteDeleteAsync();
            var deletedAttempts = await db.ExperimentTaskAttempts.ExecuteDeleteAsync();
            var deletedRatings = await db.UsabilityRatings.ExecuteDeleteAsync();
            var deletedSurveyResponses = await db.SurveyResponses.ExecuteDeleteAsync();

            await transaction.CommitAsync();
            TempData["Notice"] = $"Đã xóa dữ liệu nghiên cứu: {deletedEvents} sự kiện, {deletedAttempts} lần thực hiện tác vụ, {deletedRatings} đánh giá khả năng sử dụng và {deletedSurveyResponses} câu trả lời khảo sát.";
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return RedirectToAction(nameof(Index));
    }

    private string? GetExportPath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName ||
            !fileName.StartsWith("survey-responses-", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Path.Combine(ExportDirectory, fileName);
    }

    private static string YesNo(bool value) => value ? "Có" : "Không";

    private static byte[] CreateWorkbook(IReadOnlyList<string[]> rows)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                </Types>
                """);
            AddEntry(archive, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            AddEntry(archive, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets><sheet name="Survey responses" sheetId="1" r:id="rId1"/></sheets>
                </workbook>
                """);
            AddEntry(archive, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                </Relationships>
                """);
            AddEntry(archive, "xl/styles.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
                  <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFD9EAF7"/><bgColor indexed="64"/></patternFill></fill></fills>
                  <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
                  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
                  <cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/><xf numFmtId="0" fontId="1" fillId="1" borderId="0" applyFont="1" applyFill="1"/></cellXfs>
                </styleSheet>
                """);
            AddEntry(archive, "xl/worksheets/sheet1.xml", CreateSheet(rows));
        }

        return output.ToArray();
    }

    private static string CreateSheet(IReadOnlyList<string[]> rows)
    {
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
        for (var index = 1; index <= rows[0].Length; index++)
        {
            xml.Append("<col min=\"").Append(index).Append("\" max=\"").Append(index).Append("\" width=\"")
            .Append(index switch
            {
                1 => "10",
                2 => "18",
                3 => "22",
                4 => "48",
                _ => "60"
            }).Append("\" customWidth=\"1\"/>");
        }
        xml.Append("</cols><sheetData>");
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            xml.Append("<row r=\"").Append(rowIndex + 1).Append("\">");
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Length; columnIndex++)
            {
                var cellReference = ColumnName(columnIndex + 1) + (rowIndex + 1);
                var style = rowIndex == 0 ? " s=\"1\"" : "";
                xml.Append("<c r=\"").Append(cellReference).Append("\"").Append(style).Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                    .Append(WebUtility.HtmlEncode(rows[rowIndex][columnIndex])).Append("</t></is></c>");
            }
            xml.Append("</row>");
        }
        return xml.Append("</sheetData><autoFilter ref=\"A1:E").Append(rows.Count).Append("\"/></worksheet>").ToString();
    }

    private static string ColumnName(int column)
    {
        var name = new StringBuilder();
        while (column > 0)
        {
            column--;
            name.Insert(0, (char)('A' + column % 26));
            column /= 26;
        }
        return name.ToString();
    }

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}

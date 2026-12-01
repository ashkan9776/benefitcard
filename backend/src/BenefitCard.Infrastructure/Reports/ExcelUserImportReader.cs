using System.Globalization;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using ClosedXML.Excel;

namespace BenefitCard.Infrastructure.Reports;

/// <summary>Reads the user import workbook. Columns are located by header (Persian or English), not by position.</summary>
public sealed class ExcelUserImportReader : IUserImportReader
{
    private static readonly Dictionary<string, string[]> Headers = new()
    {
        ["mobile"] = ["موبایل", "شماره موبایل", "تلفن همراه", "mobile"],
        ["fullName"] = ["نام و نام خانوادگی", "نام", "fullname", "full name", "name"],
        ["nationalCode"] = ["کد ملی", "nationalcode", "national code"],
        ["employeeCode"] = ["کد پرسنلی", "employeecode", "employee code"],
    };

    public IReadOnlyList<ImportSheetRow> Read(Stream xlsx, int maxRows)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(xlsx); }
        catch (Exception) { throw new AppValidationException("file", "فایل اکسل قابل خواندن نیست."); }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault() ?? throw new AppValidationException("file", "فایل هیچ برگه‌ای ندارد.");
            var used = ws.RangeUsed();
            if (used is null) return [];

            var headerRow = used.FirstRow().RowNumber();
            var map = new Dictionary<string, int>();
            foreach (var cell in ws.Row(headerRow).CellsUsed())
            {
                var text = cell.GetString().Trim().ToLowerInvariant();
                foreach (var (key, names) in Headers)
                    if (names.Contains(text) && !map.ContainsKey(key)) map[key] = cell.Address.ColumnNumber;
            }
            if (!map.ContainsKey("mobile") || !map.ContainsKey("fullName"))
                throw new AppValidationException("file", "ستون‌های «موبایل» و «نام و نام خانوادگی» در ردیف اول یافت نشد. از فایل نمونه استفاده کنید.");

            var rows = new List<ImportSheetRow>();
            var last = used.LastRow().RowNumber();
            if (last - headerRow > maxRows) throw new AppValidationException("file", $"حداکثر {maxRows} ردیف در هر فایل مجاز است.");

            for (var r = headerRow + 1; r <= last; r++)
            {
                string? Get(string key) => map.TryGetValue(key, out var col) ? CellText(ws.Cell(r, col)) : null;
                var mobile = Get("mobile");
                var name = Get("fullName");
                var nat = Get("nationalCode");
                var emp = Get("employeeCode");
                if (string.IsNullOrWhiteSpace(mobile) && string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(nat)) continue;
                rows.Add(new ImportSheetRow(r, mobile, name, nat, emp));
            }
            return rows;
        }
    }

    private static string? CellText(IXLCell cell)
    {
        var v = cell.Value;
        if (v.IsBlank) return null;
        // Numeric cells lose the leading zero (9123456789) — the normalizer restores it.
        if (v.IsNumber) return ((long)Math.Round(v.GetNumber())).ToString(CultureInfo.InvariantCulture);
        return cell.GetString().Trim();
    }

    public byte[] CreateTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("کاربران");
        ws.RightToLeft = true;
        string[] headers = ["موبایل", "نام و نام خانوادگی", "کد ملی", "کد پرسنلی"];
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#DBEAFE");
            ws.Column(i + 1).Width = i == 1 ? 32 : 18;
            ws.Column(i + 1).Style.NumberFormat.Format = "@"; // keep leading zeros
        }
        ws.SheetView.FreezeRows(1);

        var help = wb.Worksheets.Add("راهنما");
        help.RightToLeft = true;
        string[] lines =
        [
            "راهنمای تکمیل فایل ورود کاربران",
            "• ستون «موبایل» و «نام و نام خانوادگی» الزامی است.",
            "• شماره موبایل به یکی از شکل‌های 09123456789 یا 9123456789 یا +989123456789 قابل قبول است.",
            "• کد ملی اختیاری است ولی در صورت وارد کردن باید معتبر باشد.",
            "• شماره‌های تکراری در فایل رد می‌شوند. کاربران موجود تکراری ساخته نمی‌شوند.",
            "• حداکثر ۱۰٬۰۰۰ ردیف و حجم ۵ مگابایت.",
        ];
        for (var i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
        help.Cell(1, 1).Style.Font.Bold = true;
        help.Column(1).Width = 90;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}

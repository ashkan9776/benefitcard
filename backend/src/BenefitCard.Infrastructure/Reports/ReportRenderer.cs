using System.Globalization;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BenefitCard.Infrastructure.Reports;

public sealed class ReportOptions
{
    public const string Section = "Reports";
    /// <summary>QuestPDF license tier: "Community" (free only for organizations under the revenue threshold), "Professional" or "Enterprise".</summary>
    public string QuestPdfLicense { get; set; } = "Community";
    public string SystemName { get; set; } = "سامانه مدیریت کارت رفاهی";
}

/// <summary>Excel (ClosedXML) and PDF (QuestPDF) rendering with RTL layout, Persian font and Jalali dates.</summary>
public sealed class ReportRenderer : IReportRenderer
{
    private const string Font = "Vazirmatn";
    private static readonly object FontLock = new();
    private static bool _fontsRegistered;
    private readonly ReportOptions _options;

    public ReportRenderer(Microsoft.Extensions.Options.IOptions<ReportOptions> options)
    {
        _options = options.Value;
        QuestPDF.Settings.License = _options.QuestPdfLicense switch
        {
            "Professional" => LicenseType.Professional,
            "Enterprise" => LicenseType.Enterprise,
            _ => LicenseType.Community,
        };
        EnsureFonts();
    }

    private static void EnsureFonts()
    {
        lock (FontLock)
        {
            if (_fontsRegistered) return;
            var asm = typeof(ReportRenderer).Assembly;
            foreach (var name in asm.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
            {
                using var s = asm.GetManifestResourceStream(name)!;
                QuestPDF.Drawing.FontManager.RegisterFontFromStream(s);
            }
            _fontsRegistered = true;
        }
    }

    public RenderedFile RenderExcel(TabularDocument doc, string fileBaseName)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("گزارش");
        ws.RightToLeft = true;
        ws.Style.Font.FontName = "Tahoma";

        var row = 1;
        ws.Cell(row, 1).Value = doc.Title;
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        ws.Range(row, 1, row, Math.Max(1, doc.Columns.Count)).Merge();
        row++;
        foreach (var (k, v) in doc.Metadata)
        {
            ws.Cell(row, 1).Value = k;
            ws.Cell(row, 1).Style.Font.FontColor = XLColor.Gray;
            ws.Cell(row, 2).Value = v;
            row++;
        }
        row++;

        var headerRow = row;
        for (var c = 0; c < doc.Columns.Count; c++)
        {
            var cell = ws.Cell(row, c + 1);
            cell.Value = doc.Columns[c].Title;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        foreach (var r in doc.Rows)
        {
            row++;
            for (var c = 0; c < doc.Columns.Count; c++)
            {
                var col = doc.Columns[c];
                var cell = ws.Cell(row, c + 1);
                var value = r.GetValueOrDefault(col.Key);
                switch (value)
                {
                    case null: break;
                    case decimal d: cell.Value = d; cell.Style.NumberFormat.Format = col.Kind == ColumnKind.Money ? "#,##0" : "#,##0.##"; break;
                    case int i: cell.Value = i; break;
                    case long l: cell.Value = l; break;
                    case DateOnly dateOnly: cell.Value = Jalali.FormatDate(dateOnly); break;
                    case DateTimeOffset dto: cell.Value = col.Kind == ColumnKind.Date ? Jalali.FormatDate(dto.ToOffset(Jalali.IranOffset).DateTime) : Jalali.FormatDateTime(dto); break;
                    case DateTime dt: cell.Value = Jalali.FormatDate(dt); break;
                    default: cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture); break;
                }
                // Long digit strings (serials, mobiles) must stay text so Excel does not mangle them.
                if (value is string) cell.Style.NumberFormat.Format = "@";
            }
        }

        if (doc.Columns.Count > 0)
        {
            var table = ws.Range(headerRow, 1, Math.Max(row, headerRow), doc.Columns.Count);
            table.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
            table.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");
            ws.SheetView.FreezeRows(headerRow);
            ws.Range(headerRow, 1, headerRow, doc.Columns.Count).SetAutoFilter();
            for (var c = 1; c <= doc.Columns.Count; c++)
            {
                var max = doc.Rows.Take(500).Select(r => Convert.ToString(r.GetValueOrDefault(doc.Columns[c - 1].Key))?.Length ?? 0).DefaultIfEmpty(0).Max();
                ws.Column(c).Width = Math.Clamp(Math.Max(max, doc.Columns[c - 1].Title.Length) * 1.3 + 2, 8, 60);
            }
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return new RenderedFile(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileBaseName + ".xlsx");
    }

    public RenderedFile RenderPdf(TabularDocument doc, string fileBaseName)
    {
        var bytes = Document.Create(container => container.Page(page =>
        {
            page.Size(doc.Columns.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(24);
            page.ContentFromRightToLeft();
            page.DefaultTextStyle(x => x.FontFamily(Font).FontSize(8.5f).FontColor("#0F172A"));

            page.Header().PaddingBottom(10).Column(col =>
            {
                col.Item().Row(r =>
                {
                    r.RelativeItem().Text(doc.Title).FontSize(15).Bold().FontColor("#1E3A8A");
                    r.AutoItem().AlignMiddle().Text(_options.SystemName).FontSize(9).FontColor("#64748B");
                });
                col.Item().PaddingTop(4).Text(t =>
                {
                    foreach (var (k, v) in doc.Metadata)
                    {
                        t.Span($"{k}: ").FontColor("#64748B");
                        t.Span(v + "     ");
                    }
                });
                col.Item().PaddingTop(6).LineHorizontal(1).LineColor("#E2E8F0");
            });

            page.Content().Table(table =>
            {
                table.ColumnsDefinition(c => { foreach (var _ in doc.Columns) c.RelativeColumn(); });
                table.Header(h =>
                {
                    foreach (var col in doc.Columns)
                        h.Cell().Background("#EFF6FF").BorderBottom(1).BorderColor("#BFDBFE").PaddingVertical(5).PaddingHorizontal(4)
                            .Text(col.Title).Bold().FontColor("#1E3A8A");
                });
                var i = 0;
                foreach (var r in doc.Rows)
                {
                    var bg = i++ % 2 == 0 ? "#FFFFFF" : "#F8FAFC";
                    foreach (var col in doc.Columns)
                        table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(4).PaddingHorizontal(4)
                            .Text(Format(r.GetValueOrDefault(col.Key), col.Kind));
                }
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(8).FontColor("#64748B"));
                t.Span("صفحه ");
                t.CurrentPageNumber();
                t.Span(" از ");
                t.TotalPages();
            });
        })).GeneratePdf();

        return new RenderedFile(bytes, "application/pdf", fileBaseName + ".pdf");
    }

    private static string Format(object? value, ColumnKind kind) => value switch
    {
        null => "—",
        decimal d => d.ToString(kind == ColumnKind.Money ? "#,##0" : "#,##0.##", CultureInfo.InvariantCulture),
        DateOnly d => Jalali.FormatDate(d),
        DateTimeOffset d => kind == ColumnKind.Date ? Jalali.FormatDate(d.ToOffset(Jalali.IranOffset).DateTime) : Jalali.FormatDateTime(d),
        DateTime d => Jalali.FormatDate(d),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };
}

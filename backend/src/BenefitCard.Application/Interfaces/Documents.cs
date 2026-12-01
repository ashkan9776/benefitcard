namespace BenefitCard.Application.Interfaces;

public enum ColumnKind { Text, Number, Money, Date, DateTime, Status }

public sealed record ReportColumn(string Key, string Title, ColumnKind Kind = ColumnKind.Text);

/// <summary>Format-neutral tabular document rendered to Excel/PDF by infrastructure.</summary>
public sealed record TabularDocument(
    string Title,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    IReadOnlyList<KeyValuePair<string, string>> Metadata);

public sealed record RenderedFile(byte[] Content, string ContentType, string FileName);

public interface IReportRenderer
{
    RenderedFile RenderExcel(TabularDocument doc, string fileBaseName);
    RenderedFile RenderPdf(TabularDocument doc, string fileBaseName);
}

public sealed record ImportSheetRow(int RowNumber, string? Mobile, string? FullName, string? NationalCode, string? EmployeeCode);

public interface IUserImportReader
{
    /// <summary>Reads the first worksheet. Throws AppValidationException for structurally invalid files.</summary>
    IReadOnlyList<ImportSheetRow> Read(Stream xlsx, int maxRows);
    byte[] CreateTemplate();
}

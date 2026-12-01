namespace BenefitCard.Contracts.Reports;

public sealed record ReportDefinitionDto(string Code, string Title, string Description, IReadOnlyList<string> Filters);

public sealed record ReportColumnDto(string Key, string Title, string Type);

public sealed record ReportResultDto(
    string Code, string Title, IReadOnlyList<ReportColumnDto> Columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int Page, int PageSize, int TotalCount, DateTimeOffset GeneratedAt, bool IncludesSimulated);

public class ReportQuery : PageQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? UserId { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
}

public sealed record ExportReportRequest(string ReportCode, string Format, ReportFilters? Filters);

public sealed record ReportFilters(DateOnly? From, DateOnly? To, Guid? CompanyId, Guid? UserId, string? Status, string? Type, string? Search);

namespace BenefitCard.Contracts;

public sealed record ApiResponse<T>(T Data, string? RequestId)
{
    public bool Success => true;
}

public sealed record ApiErrorBody(string Code, string Message, IReadOnlyList<ApiErrorDetail> Details);
public sealed record ApiErrorDetail(string? Field, string Message);

public sealed record ApiErrorResponse(ApiErrorBody Error, string? RequestId)
{
    public bool Success => false;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Common list query. Sort is a whitelisted column key; order is "asc" | "desc".</summary>
public class PageQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? Sort { get; set; }
    public string? Order { get; set; }
}

public sealed record SetStatusRequest(bool IsActive, string? Reason);

public sealed record BulkItemError(Guid Id, string Code, string Message);

public sealed record LookupItem(string Id, string Label, string? Hint = null);

public sealed record SystemInfoDto(string Name, string Version, bool DemoMode, bool SmsMock, string BalanceSource, string TransactionSource);

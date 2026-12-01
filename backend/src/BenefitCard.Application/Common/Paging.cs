using System.Linq.Expressions;
using BenefitCard.Contracts;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Common;

public static class Paging
{
    public const int MaxPageSize = 100;
    public const int MaxExportRows = 50_000;

    public static (int Page, int PageSize) Normalize(PageQuery q) =>
        (Math.Max(1, q.Page), Math.Clamp(q.PageSize, 1, MaxPageSize));

    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PageQuery q, CancellationToken ct)
    {
        var (page, size) = Normalize(q);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<T>(items, page, size, total);
    }

    /// <summary>Whitelisted sorting: unknown keys fall back to the default, so clients cannot sort by arbitrary columns.</summary>
    public static IQueryable<T> ApplySort<T>(this IQueryable<T> query, string? sort, string? order,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>> columns, string defaultKey, bool defaultDescending = true)
    {
        var key = sort is not null && columns.ContainsKey(sort) ? sort : defaultKey;
        var desc = order is null ? (key == defaultKey && defaultDescending) : order.Equals("desc", StringComparison.OrdinalIgnoreCase);
        return desc ? query.OrderByDescending(columns[key]) : query.OrderBy(columns[key]);
    }

    public static string? CleanSearch(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = Domain.ValueObjects.MobileNumber.ToAsciiDigits(s.Trim());
        return t.Length > 100 ? t[..100] : t;
    }
}

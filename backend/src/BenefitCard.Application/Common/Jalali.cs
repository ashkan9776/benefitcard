using System.Globalization;

namespace BenefitCard.Application.Common;

/// <summary>Persian (Jalali) calendar helpers for period grouping and export formatting.</summary>
public static class Jalali
{
    private static readonly PersianCalendar Calendar = new();
    public static readonly TimeSpan IranOffset = TimeSpan.FromHours(3.5);

    public static (int Year, int Month) YearMonth(DateTime date) => (Calendar.GetYear(date), Calendar.GetMonth(date));

    public static (int Year, int Month) YearMonth(DateTimeOffset date) => YearMonth(date.ToOffset(IranOffset).DateTime);

    public static string Label(int year, int month) => $"{year:0000}/{month:00}";

    public static string FormatDate(DateTime d) => $"{Calendar.GetYear(d):0000}/{Calendar.GetMonth(d):00}/{Calendar.GetDayOfMonth(d):00}";
    public static string FormatDate(DateOnly d) => FormatDate(d.ToDateTime(TimeOnly.MinValue));
    public static string FormatDateTime(DateTimeOffset d)
    {
        var local = d.ToOffset(IranOffset).DateTime;
        return $"{FormatDate(local)} {local:HH:mm}";
    }

    /// <summary>The last <paramref name="count"/> Jalali months ending with the month containing <paramref name="now"/>, oldest first.</summary>
    public static IReadOnlyList<(int Year, int Month)> LastMonths(DateTimeOffset now, int count)
    {
        var (y, m) = YearMonth(now);
        var list = new List<(int, int)>(count);
        for (var i = 0; i < count; i++)
        {
            list.Add((y, m));
            m--; if (m == 0) { m = 12; y--; }
        }
        list.Reverse();
        return list;
    }

    /// <summary>UTC instant of the first day of the Jalali month (Iran time).</summary>
    public static DateTimeOffset StartOfMonth(int year, int month)
    {
        var local = Calendar.ToDateTime(year, month, 1, 0, 0, 0, 0);
        return new DateTimeOffset(local, IranOffset).ToUniversalTime();
    }
}

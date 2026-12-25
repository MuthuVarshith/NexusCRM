using Microsoft.EntityFrameworkCore;

namespace NexusCRM.Application.Common;

public enum DateRangePreset { Today, Week, Month, Quarter, Custom }

public class DateRangeQuery
{
    public DateRangePreset Range { get; set; } = DateRangePreset.Month;

    /// <summary>First day, used when <see cref="Range"/> is Custom.</summary>
    public DateOnly? From { get; set; }

    /// <summary>Last day, included in the range.</summary>
    public DateOnly? To { get; set; }
}

/// <summary>Half-open: <see cref="Start"/> is included and <see cref="End"/> is not.</summary>
public record DateRange(DateTimeOffset Start, DateTimeOffset End, DateOnly FirstDay, DateOnly LastDay);

/// <summary>Turns calendar ideas such as "today" into instants, using the organization's time zone.</summary>
public class TenantClock(IAppDbContext db, WorkContext work, TimeProvider clock)
{
    private TimeZoneInfo? _zone;

    public async Task<TimeZoneInfo> ZoneAsync(CancellationToken ct)
    {
        if (_zone is not null) return _zone;
        var id = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.TimeZone).FirstAsync(ct);
        return _zone = TimeZoneInfo.FindSystemTimeZoneById(id);
    }

    public async Task<DateOnly> LocalDateAsync(CancellationToken ct) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), await ZoneAsync(ct)).DateTime);

    public async Task<(DateTimeOffset Start, DateTimeOffset End)> TodayAsync(CancellationToken ct)
    {
        var zone = await ZoneAsync(ct);
        var today = await LocalDateAsync(ct);
        return (StartOfDay(today, zone), StartOfDay(today.AddDays(1), zone));
    }

    public async Task<DateRange> ResolveAsync(DateRangeQuery query, CancellationToken ct) =>
        Resolve(query, await LocalDateAsync(ct), await ZoneAsync(ct));

    public static DateRange Resolve(DateRangeQuery query, DateOnly today, TimeZoneInfo zone)
    {
        var (first, last) = query.Range switch
        {
            DateRangePreset.Today => (today, today),
            DateRangePreset.Week => Span(today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), d => d.AddDays(7)),
            DateRangePreset.Quarter => Span(new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1), d => d.AddMonths(3)),
            DateRangePreset.Custom => Custom(query, today),
            _ => Span(new DateOnly(today.Year, today.Month, 1), d => d.AddMonths(1))
        };
        return new DateRange(StartOfDay(first, zone), StartOfDay(last.AddDays(1), zone), first, last);

        static (DateOnly, DateOnly) Span(DateOnly start, Func<DateOnly, DateOnly> next) => (start, next(start).AddDays(-1));
    }

    private static (DateOnly, DateOnly) Custom(DateRangeQuery query, DateOnly today)
    {
        var last = query.To ?? today;
        var first = query.From ?? last.AddDays(-29);
        if (first > last) throw new Domain.Common.DomainException("The start date must be before the end date.");
        if (last.DayNumber - first.DayNumber > 366 * 5) throw new Domain.Common.DomainException("Choose a range of up to five years.");
        return (first, last);
    }

    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        // Some zones skip midnight when daylight saving starts; the day then begins at the first valid time.
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(30);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}

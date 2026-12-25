using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Common;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Reports;

public record DashboardTotals(
    int TotalLeads, int NewLeads, int NewLeadsThisMonth, int QualifiedLeads, int ConvertedLeads, decimal LeadConversionRate,
    int TotalContacts, int TotalCompanies, int ActiveDeals, decimal OpenPipelineValue, decimal WeightedPipelineValue,
    int WonDeals, int LostDeals, decimal WonValue, decimal WinRate);

public record MonthlyValue(DateOnly Month, decimal Value, int Count);

public record StageSlice(string Pipeline, string Stage, int Deals, decimal Value);

public record RepPerformance(Guid UserId, string Name, int OpenDeals, int WonDeals, int LostDeals, decimal WonValue);

public record DashboardDto(
    DateOnly FirstDay, DateOnly LastDay, string Currency, bool IsTeamView, DateTimeOffset GeneratedAt, DashboardTotals Totals,
    IReadOnlyList<MonthlyValue> MonthlyRevenue, IReadOnlyList<StageSlice> Pipeline,
    IReadOnlyList<RepPerformance> Representatives, IReadOnlyList<TimelineItemDto> RecentActivities,
    IReadOnlyList<TaskDto> UpcomingTasks);

/// <summary>
/// Everything on the overview page. Numbers cover the records the caller may see: a representative gets their own
/// figures, a manager gets the organization's.
/// </summary>
public class DashboardService(
    IAppDbContext db, RecordAccess access, WorkContext work, TenantClock tenantClock, ActivityService activities,
    TaskService tasks, SummaryCache cache, TimeProvider clock)
{
    private const int RevenueMonths = 12;

    public Task<DashboardDto> GetAsync(DateRangeQuery query, bool refresh, CancellationToken ct) =>
        cache.GetOrCreateAsync($"dashboard:{query.Range}:{query.From:o}:{query.To:o}", refresh, () => BuildAsync(query, ct), ct);

    private async Task<DashboardDto> BuildAsync(DateRangeQuery query, CancellationToken ct)
    {
        var range = await tenantClock.ResolveAsync(query, ct);
        var currency = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Currency).FirstAsync(ct);
        var recent = await activities.ListAsync(new TimelineQuery { PageSize = 8 }, ct);
        var upcoming = await tasks.ListAsync(
            new TaskListQuery { Status = TaskFilter.Open, AssigneeId = work.UserId, PageSize = 8 }, ct);

        return new DashboardDto(
            range.FirstDay, range.LastDay, currency, work.Can(Permission.ViewAllDeals), clock.GetUtcNow(),
            await TotalsAsync(range, ct), await MonthlyRevenueAsync(ct), await PipelineAsync(ct),
            await RepresentativesAsync(range, ct), recent.Items, upcoming.Items);
    }

    private async Task<DashboardTotals> TotalsAsync(DateRange range, CancellationToken ct)
    {
        var (start, end) = (range.Start, range.End);
        var month = await tenantClock.ResolveAsync(new DateRangeQuery { Range = DateRangePreset.Month }, ct);

        // One pass over each table with conditional counts, instead of one query per tile.
        var leads = await access.Leads().GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            New = g.Count(l => l.CreatedAt >= start && l.CreatedAt < end),
            NewThisMonth = g.Count(l => l.CreatedAt >= month.Start && l.CreatedAt < month.End),
            Qualified = g.Count(l => l.QualifiedAt >= start && l.QualifiedAt < end),
            Converted = g.Count(l => l.ConvertedAt >= start && l.ConvertedAt < end),
            ConvertedOfNew = g.Count(l => l.CreatedAt >= start && l.CreatedAt < end && l.ConvertedAt != null)
        }).SingleOrDefaultAsync(ct);

        var deals = await access.Deals().GroupBy(_ => 1).Select(g => new
        {
            Active = g.Count(d => d.Status == DealStatus.Open),
            OpenValue = g.Sum(d => d.Status == DealStatus.Open ? d.BaseValue : 0m),
            Weighted = g.Sum(d => d.Status == DealStatus.Open ? d.BaseValue * d.Probability / 100m : 0m),
            Won = g.Count(d => d.Status == DealStatus.Won && d.ClosedAt >= start && d.ClosedAt < end),
            Lost = g.Count(d => d.Status == DealStatus.Lost && d.ClosedAt >= start && d.ClosedAt < end),
            WonValue = g.Sum(d => d.Status == DealStatus.Won && d.ClosedAt >= start && d.ClosedAt < end ? d.BaseValue : 0m)
        }).SingleOrDefaultAsync(ct);

        return new DashboardTotals(
            leads?.Total ?? 0, leads?.New ?? 0, leads?.NewThisMonth ?? 0, leads?.Qualified ?? 0, leads?.Converted ?? 0,
            Rate.Percent(leads?.ConvertedOfNew ?? 0, leads?.New ?? 0),
            await access.Contacts().CountAsync(ct), await access.Companies().CountAsync(ct),
            deals?.Active ?? 0, deals?.OpenValue ?? 0, decimal.Round(deals?.Weighted ?? 0, 2),
            deals?.Won ?? 0, deals?.Lost ?? 0, deals?.WonValue ?? 0,
            Rate.Percent(deals?.Won ?? 0, (deals?.Won ?? 0) + (deals?.Lost ?? 0)));
    }

    private async Task<IReadOnlyList<MonthlyValue>> MonthlyRevenueAsync(CancellationToken ct)
    {
        var zone = await tenantClock.ZoneAsync(ct);
        var today = await tenantClock.LocalDateAsync(ct);
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1 - RevenueMonths);
        var start = TenantClock.StartOfDay(firstMonth, zone);
        var zoneId = zone.Id;

        var byMonth = await access.Deals()
            .Where(d => d.Status == DealStatus.Won && d.ClosedAt >= start)
            .Select(d => new { Local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(d.ClosedAt!.Value.UtcDateTime, zoneId), d.BaseValue })
            .GroupBy(d => new { d.Local.Year, d.Local.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Value = g.Sum(d => d.BaseValue), Count = g.Count() })
            .ToListAsync(ct);

        return Enumerable.Range(0, RevenueMonths).Select(firstMonth.AddMonths).Select(month =>
        {
            var found = byMonth.FirstOrDefault(m => m.Year == month.Year && m.Month == month.Month);
            return new MonthlyValue(month, found?.Value ?? 0, found?.Count ?? 0);
        }).ToList();
    }

    private async Task<IReadOnlyList<StageSlice>> PipelineAsync(CancellationToken ct)
    {
        var slices = await access.Deals().Where(d => d.Status == DealStatus.Open)
            .GroupBy(d => new { Pipeline = d.Pipeline.Name, d.Pipeline.IsDefault, Stage = d.Stage.Name, d.Stage.Position })
            .Select(g => new { g.Key, Deals = g.Count(), Value = g.Sum(d => d.BaseValue) })
            .ToListAsync(ct);
        return slices.OrderByDescending(s => s.Key.IsDefault).ThenBy(s => s.Key.Pipeline).ThenBy(s => s.Key.Position)
            .Select(s => new StageSlice(s.Key.Pipeline, s.Key.Stage, s.Deals, s.Value)).ToList();
    }

    private async Task<IReadOnlyList<RepPerformance>> RepresentativesAsync(DateRange range, CancellationToken ct)
    {
        var (start, end) = (range.Start, range.End);
        var rows = await access.Deals()
            .Where(d => d.OwnerId != null && (d.Status == DealStatus.Open || (d.ClosedAt >= start && d.ClosedAt < end)))
            .GroupBy(d => new { Id = d.OwnerId!.Value, d.Owner!.User.FirstName, d.Owner.User.LastName })
            .Select(g => new
            {
                g.Key,
                Open = g.Count(d => d.Status == DealStatus.Open),
                Won = g.Count(d => d.Status == DealStatus.Won),
                Lost = g.Count(d => d.Status == DealStatus.Lost),
                WonValue = g.Sum(d => d.Status == DealStatus.Won ? d.BaseValue : 0m)
            })
            .OrderByDescending(r => r.WonValue).ThenByDescending(r => r.Won).ThenByDescending(r => r.Open).Take(10)
            .ToListAsync(ct);
        return rows.Select(r => new RepPerformance(
            r.Key.Id, $"{r.Key.FirstName} {r.Key.LastName}", r.Open, r.Won, r.Lost, r.WonValue)).ToList();
    }
}

public static class Rate
{
    public static decimal Percent(decimal part, decimal whole) => whole == 0 ? 0 : decimal.Round(part / whole * 100, 1);
}

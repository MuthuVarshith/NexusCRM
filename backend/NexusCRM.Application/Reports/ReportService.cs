using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Reports;

public enum ReportKind { Leads, LeadConversion, Revenue, Deals, Sales, Pipeline, Activities, Tasks }

public enum ReportColumnType { Text, Number, Money, Percent }

public record ReportColumn(string Label, ReportColumnType Type);

/// <summary>
/// One shape for every report, so the table, the chart and the CSV export are each written once.
/// Cells follow <see cref="Columns"/>; the first column is always the label.
/// </summary>
/// <param name="ChartColumn">Index of the column worth plotting against the label.</param>
public record ReportResult(
    ReportKind Kind, string Title, string Description, DateOnly FirstDay, DateOnly LastDay, string Currency,
    IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object>> Rows, IReadOnlyList<object>? Totals, int ChartColumn);

public class ReportQuery : DateRangeQuery
{
    /// <summary>Limits per-person reports to one team.</summary>
    public Guid? TeamId { get; set; }
}

public class ReportService(IAppDbContext db, RecordAccess access, WorkContext work, TenantClock tenantClock, TimeProvider clock)
{
    private static ReportColumn Text(string label) => new(label, ReportColumnType.Text);
    private static ReportColumn Number(string label) => new(label, ReportColumnType.Number);
    private static ReportColumn Money(string label) => new(label, ReportColumnType.Money);
    private static ReportColumn Percent(string label) => new(label, ReportColumnType.Percent);

    public async Task<ReportResult> GetAsync(ReportKind kind, ReportQuery query, CancellationToken ct)
    {
        var range = await tenantClock.ResolveAsync(query, ct);
        var currency = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Currency).FirstAsync(ct);
        var content = kind switch
        {
            ReportKind.Leads => await LeadsAsync(range, ct),
            ReportKind.LeadConversion => await LeadConversionAsync(range, ct),
            ReportKind.Revenue => await RevenueAsync(range, ct),
            ReportKind.Deals => await DealsAsync(range, ct),
            ReportKind.Sales => await SalesAsync(range, query.TeamId, ct),
            ReportKind.Pipeline => await PipelineAsync(range, ct),
            ReportKind.Activities => await ActivitiesAsync(range, query.TeamId, ct),
            _ => await TasksAsync(range, query.TeamId, ct)
        };
        return new ReportResult(kind, content.Title, content.Description, range.FirstDay, range.LastDay, currency,
            content.Columns, content.Rows, content.Totals, content.ChartColumn);
    }

    public async Task<FileContent> ExportAsync(ReportKind kind, ReportQuery query, CancellationToken ct)
    {
        var report = await GetAsync(kind, query, ct);
        var headers = report.Columns.Select(c => c.Type switch
        {
            ReportColumnType.Money => $"{c.Label} ({report.Currency})",
            ReportColumnType.Percent => $"{c.Label} (%)",
            _ => c.Label
        }).ToList();
        var rows = report.Totals is null ? report.Rows : [.. report.Rows, report.Totals];
        return Csv.Write($"{kind.ToString().ToLowerInvariant()}-{report.FirstDay:yyyyMMdd}-{report.LastDay:yyyyMMdd}.csv", headers, rows);
    }

    private sealed record Content(
        string Title, string Description, ReportColumn[] Columns, List<object[]> Rows, object[]? Totals, int ChartColumn);

    private async Task<Content> LeadsAsync(DateRange range, CancellationToken ct)
    {
        var rows = await access.Leads()
            .Where(l => l.CreatedAt >= range.Start && l.CreatedAt < range.End)
            .GroupBy(l => l.Source)
            .Select(g => new
            {
                Source = g.Key,
                Total = g.Count(),
                Qualified = g.Count(l => l.QualifiedAt != null),
                Converted = g.Count(l => l.ConvertedAt != null),
                Score = g.Average(l => (decimal)l.Score)
            }).OrderByDescending(r => r.Total).ToListAsync(ct);
        var total = rows.Sum(r => r.Total);
        return new("Lead generation", "Leads created in the period, by where they came from.",
            [Text("Source"), Number("New leads"), Number("Qualified"), Number("Converted"), Percent("Conversion rate"), Number("Average score")],
            rows.Select(r => new object[]
            {
                Words(r.Source.ToString()), r.Total, r.Qualified, r.Converted, Rate.Percent(r.Converted, r.Total), decimal.Round(r.Score, 1)
            }).ToList(),
            ["Total", total, rows.Sum(r => r.Qualified), rows.Sum(r => r.Converted), Rate.Percent(rows.Sum(r => r.Converted), total),
                total == 0 ? 0m : decimal.Round(rows.Sum(r => r.Score * r.Total) / total, 1)], 1);
    }

    private async Task<Content> LeadConversionAsync(DateRange range, CancellationToken ct)
    {
        var zoneId = (await tenantClock.ZoneAsync(ct)).Id;
        var found = await access.Leads()
            .Where(l => l.CreatedAt >= range.Start && l.CreatedAt < range.End)
            .Select(l => new
            {
                Local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(l.CreatedAt.UtcDateTime, zoneId),
                Qualified = l.QualifiedAt != null,
                Converted = l.ConvertedAt != null
            })
            .GroupBy(l => new { l.Local.Year, l.Local.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Count(), Qualified = g.Count(l => l.Qualified), Converted = g.Count(l => l.Converted) })
            .ToListAsync(ct);
        var rows = Months(range).Select(m =>
        {
            var row = found.FirstOrDefault(f => f.Year == m.Year && f.Month == m.Month);
            var (total, qualified, converted) = (row?.Total ?? 0, row?.Qualified ?? 0, row?.Converted ?? 0);
            return new object[] { MonthName(m), total, qualified, converted, Rate.Percent(qualified, total), Rate.Percent(converted, total) };
        }).ToList();
        int allTotal = found.Sum(f => f.Total), allQualified = found.Sum(f => f.Qualified), allConverted = found.Sum(f => f.Converted);
        return new("Lead conversion", "What became of the leads created in each month.",
            [Text("Month created"), Number("Leads"), Number("Qualified"), Number("Converted"), Percent("Qualification rate"), Percent("Conversion rate")],
            rows, ["Total", allTotal, allQualified, allConverted, Rate.Percent(allQualified, allTotal), Rate.Percent(allConverted, allTotal)], 5);
    }

    private sealed record ClosedMonth(int Year, int Month, int Won, int Lost, decimal WonValue, decimal LostValue);

    private async Task<List<ClosedMonth>> ClosedByMonthAsync(DateRange range, CancellationToken ct)
    {
        var zoneId = (await tenantClock.ZoneAsync(ct)).Id;
        return await access.Deals()
            .Where(d => d.ClosedAt >= range.Start && d.ClosedAt < range.End)
            .Select(d => new { Local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(d.ClosedAt!.Value.UtcDateTime, zoneId), d.Status, d.BaseValue })
            .GroupBy(d => new { d.Local.Year, d.Local.Month })
            .Select(g => new ClosedMonth(
                g.Key.Year, g.Key.Month,
                g.Count(d => d.Status == DealStatus.Won), g.Count(d => d.Status == DealStatus.Lost),
                g.Sum(d => d.Status == DealStatus.Won ? d.BaseValue : 0m), g.Sum(d => d.Status == DealStatus.Lost ? d.BaseValue : 0m)))
            .ToListAsync(ct);
    }

    private static ClosedMonth For(List<ClosedMonth> found, DateOnly m) =>
        found.FirstOrDefault(f => f.Year == m.Year && f.Month == m.Month) ?? new(m.Year, m.Month, 0, 0, 0, 0);

    private async Task<Content> RevenueAsync(DateRange range, CancellationToken ct)
    {
        var found = await ClosedByMonthAsync(range, ct);
        static decimal Average(decimal value, int count) => count == 0 ? 0 : decimal.Round(value / count, 2);
        var (won, value) = (found.Sum(f => f.Won), found.Sum(f => f.WonValue));
        return new("Revenue", "Value of won deals, by the month they closed.",
            [Text("Month"), Number("Won deals"), Money("Revenue"), Money("Average deal")],
            Months(range).Select(m => For(found, m) is var f
                ? new object[] { MonthName(m), f.Won, f.WonValue, Average(f.WonValue, f.Won) } : []).ToList(),
            ["Total", won, value, Average(value, won)], 2);
    }

    private async Task<Content> DealsAsync(DateRange range, CancellationToken ct)
    {
        var found = await ClosedByMonthAsync(range, ct);
        var (won, lost) = (found.Sum(f => f.Won), found.Sum(f => f.Lost));
        return new("Won and lost deals", "Deals closed in each month and the share that was won.",
            [Text("Month"), Number("Won"), Number("Lost"), Percent("Win rate"), Money("Won value"), Money("Lost value")],
            Months(range).Select(m => For(found, m) is var f
                ? new object[] { MonthName(m), f.Won, f.Lost, Rate.Percent(f.Won, f.Won + f.Lost), f.WonValue, f.LostValue } : []).ToList(),
            ["Total", won, lost, Rate.Percent(won, won + lost), found.Sum(f => f.WonValue), found.Sum(f => f.LostValue)], 3);
    }

    private async Task<Content> SalesAsync(DateRange range, Guid? teamId, CancellationToken ct)
    {
        var (start, end) = (range.Start, range.End);
        var deals = access.Deals();
        var leads = access.Leads();
        var rows = await People(teamId).Select(m => new
        {
            Name = m.User.FirstName + " " + m.User.LastName,
            Leads = leads.Count(l => l.OwnerId == m.UserId && l.CreatedAt >= start && l.CreatedAt < end),
            Open = deals.Count(d => d.OwnerId == m.UserId && d.Status == DealStatus.Open),
            Won = deals.Count(d => d.OwnerId == m.UserId && d.Status == DealStatus.Won && d.ClosedAt >= start && d.ClosedAt < end),
            Lost = deals.Count(d => d.OwnerId == m.UserId && d.Status == DealStatus.Lost && d.ClosedAt >= start && d.ClosedAt < end),
            Value = deals.Where(d => d.OwnerId == m.UserId && d.Status == DealStatus.Won && d.ClosedAt >= start && d.ClosedAt < end)
                .Sum(d => d.BaseValue)
        }).OrderByDescending(r => r.Value).ThenBy(r => r.Name).ToListAsync(ct);
        var (won, lost) = (rows.Sum(r => r.Won), rows.Sum(r => r.Lost));
        return new("Sales performance", "Results for each person in the period. Open deals are counted as of now.",
            [Text("Person"), Number("New leads"), Number("Open deals"), Number("Won"), Number("Lost"), Percent("Win rate"), Money("Revenue")],
            rows.Select(r => new object[] { r.Name, r.Leads, r.Open, r.Won, r.Lost, Rate.Percent(r.Won, r.Won + r.Lost), r.Value }).ToList(),
            ["Total", rows.Sum(r => r.Leads), rows.Sum(r => r.Open), won, lost, Rate.Percent(won, won + lost), rows.Sum(r => r.Value)], 6);
    }

    private async Task<Content> PipelineAsync(DateRange range, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var deals = access.Deals();
        var stages = await db.PipelineStages.AsNoTracking().Where(s => s.Kind == StageKind.Open)
            .OrderByDescending(s => s.Pipeline.IsDefault).ThenBy(s => s.Pipeline.Name).ThenBy(s => s.Position)
            .Select(s => new { s.Id, s.Name, Pipeline = s.Pipeline.Name, s.Pipeline.IsDefault }).ToListAsync(ct);
        var open = await deals.Where(d => d.Status == DealStatus.Open).GroupBy(d => d.StageId)
            .Select(g => new
            {
                StageId = g.Key,
                Count = g.Count(),
                Value = g.Sum(d => d.BaseValue),
                Weighted = g.Sum(d => d.BaseValue * d.Probability / 100m),
                Days = g.Average(d => (now - d.StageChangedAt).TotalDays)
            }).ToDictionaryAsync(g => g.StageId, ct);
        var entered = await db.DealStageHistory
            .Where(h => h.ChangedAt >= range.Start && h.ChangedAt < range.End && deals.Any(d => d.Id == h.DealId))
            .GroupBy(h => h.ToStageId).Select(g => new { g.Key, Count = g.Select(h => h.DealId).Distinct().Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);

        return new("Pipeline performance", "Open deals by stage as of now, and how many deals entered each stage in the period.",
            [Text("Stage"), Number("Open deals"), Money("Value"), Money("Weighted value"), Number("Average days in stage"), Number("Entered in period")],
            stages.Select(s =>
            {
                var o = open.GetValueOrDefault(s.Id);
                return new object[]
                {
                    s.IsDefault ? s.Name : $"{s.Pipeline}: {s.Name}", o?.Count ?? 0, o?.Value ?? 0m,
                    decimal.Round(o?.Weighted ?? 0, 2), decimal.Round((decimal)(o?.Days ?? 0), 1), entered.GetValueOrDefault(s.Id)
                };
            }).ToList(),
            ["Total", open.Values.Sum(o => o.Count), open.Values.Sum(o => o.Value), decimal.Round(open.Values.Sum(o => o.Weighted), 2),
                open.Count == 0 ? 0m : decimal.Round((decimal)(open.Values.Sum(o => o.Days * o.Count) / open.Values.Sum(o => o.Count)), 1),
                entered.Values.Sum()], 2);
    }

    private async Task<Content> ActivitiesAsync(DateRange range, Guid? teamId, CancellationToken ct)
    {
        var (start, end) = (range.Start, range.End);
        var log = access.Activities().Where(a => a.OccurredAt >= start && a.OccurredAt < end);
        var notes = access.Notes().Where(n => n.CreatedAt >= start && n.CreatedAt < end);
        var rows = await People(teamId).Select(m => new
        {
            Name = m.User.FirstName + " " + m.User.LastName,
            Calls = log.Count(a => a.CreatedById == m.UserId && a.Type == ActivityType.Call),
            Meetings = log.Count(a => a.CreatedById == m.UserId && a.Type == ActivityType.Meeting),
            Emails = log.Count(a => a.CreatedById == m.UserId && a.Type == ActivityType.Email),
            Other = log.Count(a => a.CreatedById == m.UserId && a.Type == ActivityType.Interaction),
            Notes = notes.Count(n => n.CreatedById == m.UserId)
        }).ToListAsync(ct);
        var table = rows.Select(r => new object[]
                { r.Name, r.Calls, r.Meetings, r.Emails, r.Other, r.Notes, r.Calls + r.Meetings + r.Emails + r.Other + r.Notes })
            .OrderByDescending(r => (int)r[6]).ToList();
        return new("Activity", "Calls, meetings, emails and notes logged by each person.",
            [Text("Person"), Number("Calls"), Number("Meetings"), Number("Emails"), Number("Other"), Number("Notes"), Number("Total")],
            table, ["Total", .. Enumerable.Range(1, 6).Select(i => (object)table.Sum(r => (int)r[i]))], 6);
    }

    private async Task<Content> TasksAsync(DateRange range, Guid? teamId, CancellationToken ct)
    {
        var (start, end, now) = (range.Start, range.End, clock.GetUtcNow());
        var due = access.Tasks().Where(t => t.DueAt >= start && t.DueAt < end);
        var rows = await People(teamId).Select(m => new
        {
            Name = m.User.FirstName + " " + m.User.LastName,
            Due = due.Count(t => t.AssigneeId == m.UserId),
            Completed = due.Count(t => t.AssigneeId == m.UserId && t.CompletedAt != null),
            OnTime = due.Count(t => t.AssigneeId == m.UserId && t.CompletedAt <= t.DueAt),
            Overdue = due.Count(t => t.AssigneeId == m.UserId && t.CompletedAt == null && t.DueAt < now)
        }).OrderByDescending(r => r.Due).ThenBy(r => r.Name).ToListAsync(ct);
        int allDue = rows.Sum(r => r.Due), allCompleted = rows.Sum(r => r.Completed);
        return new("Task completion", "Tasks due in the period, by the person responsible.",
            [Text("Person"), Number("Due"), Number("Completed"), Number("On time"), Number("Overdue"), Percent("Completion rate")],
            rows.Select(r => new object[] { r.Name, r.Due, r.Completed, r.OnTime, r.Overdue, Rate.Percent(r.Completed, r.Due) }).ToList(),
            ["Total", allDue, allCompleted, rows.Sum(r => r.OnTime), rows.Sum(r => r.Overdue), Rate.Percent(allCompleted, allDue)], 5);
    }

    private IQueryable<Domain.Tenancy.TenantMembership> People(Guid? teamId) => db.Memberships.AsNoTracking()
        .Where(m => m.IsActive)
        .WhereIf(teamId is not null, m => db.TeamMembers.Any(t => t.TeamId == teamId && t.UserId == m.UserId));

    private static IEnumerable<DateOnly> Months(DateRange range)
    {
        for (var month = new DateOnly(range.FirstDay.Year, range.FirstDay.Month, 1); month <= range.LastDay; month = month.AddMonths(1))
            yield return month;
    }

    private static string MonthName(DateOnly month) => month.ToString("MMM yyyy", CultureInfo.InvariantCulture);

    private static string Words(string pascalCase) =>
        string.Concat(pascalCase.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString()));
}

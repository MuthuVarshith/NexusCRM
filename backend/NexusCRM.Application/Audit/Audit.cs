using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;

namespace NexusCRM.Application.Audit;

public record FieldChange(string Field, string? From, string? To);

public record AuditEntryDto(
    Guid Id, string Action, string EntityType, Guid EntityId, string? UserName, DateTimeOffset OccurredAt,
    string? CorrelationId, IReadOnlyList<FieldChange> Changes);

public class AuditListQuery : ListQuery
{
    public Guid? UserId { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public string? Action { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}

public class AuditService(IAppDbContext db)
{
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditListQuery query, CancellationToken ct)
    {
        var page = await db.AuditLogs.AsNoTracking().Include(a => a.User)
            .WhereIf(query.UserId is not null, a => a.UserId == query.UserId)
            .WhereIf(!string.IsNullOrEmpty(query.EntityType), a => a.EntityType == query.EntityType)
            .WhereIf(query.EntityId is not null, a => a.EntityId == query.EntityId)
            .WhereIf(!string.IsNullOrEmpty(query.Action), a => a.Action == query.Action)
            .WhereIf(query.From is not null, a => a.OccurredAt >= query.From)
            .WhereIf(query.To is not null, a => a.OccurredAt < query.To)
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .ToPagedAsync(query, ct);
        return new(await ToEntriesAsync(page.Items, ct), page.Page, page.PageSize, page.TotalCount);
    }

    /// <summary>The change history of one record. The caller must already have checked that the record is visible.</summary>
    public async Task<IReadOnlyList<AuditEntryDto>> HistoryAsync(string entityType, Guid entityId, CancellationToken ct)
    {
        var logs = await db.AuditLogs.AsNoTracking().Include(a => a.User)
            .Where(a => a.EntityType == entityType && a.EntityId == entityId)
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Take(200)
            .ToListAsync(ct);
        return await ToEntriesAsync(logs, ct);
    }

    private async Task<IReadOnlyList<AuditEntryDto>> ToEntriesAsync(IReadOnlyList<AuditLog> logs, CancellationToken ct)
    {
        var changes = logs.ToDictionary(l => l.Id, l => ParseChanges(l.Metadata));
        var names = await ResolveNamesAsync(changes.Values.SelectMany(c => c), ct);
        string? Label(string? value) => value is not null && Guid.TryParse(value, out var id) ? names.GetValueOrDefault(id, "Removed record") : value;

        return logs.Select(l => new AuditEntryDto(
            l.Id, l.Action, l.EntityType, l.EntityId, l.User?.FullName, l.OccurredAt, l.CorrelationId,
            changes[l.Id].Select(c => new FieldChange(c.Field, Label(c.From), Label(c.To))).ToList())).ToList();
    }

    private static List<FieldChange> ParseChanges(string? metadata)
    {
        if (metadata is null) return [];
        using var json = JsonDocument.Parse(metadata);
        return json.RootElement.EnumerateObject()
            .Select(p => new FieldChange(p.Name, Value(p.Value, "from"), Value(p.Value, "to")))
            .ToList();

        static string? Value(JsonElement change, string side) =>
            change.TryGetProperty(side, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : null;
    }

    /// <summary>The log stores ids, which stay correct after a rename. Readers get the current names.</summary>
    private async Task<Dictionary<Guid, string>> ResolveNamesAsync(IEnumerable<FieldChange> changes, CancellationToken ct)
    {
        var ids = changes.SelectMany(c => new[] { c.From, c.To })
            .Select(v => Guid.TryParse(v, out var id) ? id : (Guid?)null)
            .OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0) return [];

        string[] softDelete = [QueryFilters.SoftDelete];
        var names = new Dictionary<Guid, string>();
        void AddAll(IEnumerable<PersonDto> found) { foreach (var f in found) names[f.Id] = f.Name; }

        AddAll(await db.Memberships.Where(m => ids.Contains(m.UserId))
            .Select(m => new PersonDto(m.UserId, m.User.FirstName + " " + m.User.LastName)).ToListAsync(ct));
        AddAll(await db.PipelineStages.Where(s => ids.Contains(s.Id)).Select(s => new PersonDto(s.Id, s.Name)).ToListAsync(ct));
        AddAll(await db.Pipelines.Where(p => ids.Contains(p.Id)).Select(p => new PersonDto(p.Id, p.Name)).ToListAsync(ct));
        AddAll(await db.Companies.IgnoreQueryFilters(softDelete).Where(c => ids.Contains(c.Id))
            .Select(c => new PersonDto(c.Id, c.Name)).ToListAsync(ct));
        AddAll(await db.Contacts.IgnoreQueryFilters(softDelete).Where(c => ids.Contains(c.Id))
            .Select(c => new PersonDto(c.Id, c.FirstName + " " + c.LastName)).ToListAsync(ct));
        AddAll(await db.Deals.IgnoreQueryFilters(softDelete).Where(d => ids.Contains(d.Id))
            .Select(d => new PersonDto(d.Id, d.Name)).ToListAsync(ct));
        AddAll(await db.Leads.IgnoreQueryFilters(softDelete).Where(l => ids.Contains(l.Id))
            .Select(l => new PersonDto(l.Id, l.FirstName + " " + l.LastName)).ToListAsync(ct));
        return names;
    }
}

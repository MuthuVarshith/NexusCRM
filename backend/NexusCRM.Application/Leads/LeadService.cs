using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Leads;

public class LeadService(
    IAppDbContext db, RecordAccess access, WorkContext work, EventRecorder events, Notifier notifier, TimeProvider clock)
{
    private const int MaxExportRows = 50_000;

    private static readonly SortMap<Lead> Sorts = new("-createdAt")
    {
        ["createdAt"] = l => l.CreatedAt,
        ["updatedAt"] = l => l.UpdatedAt,
        ["name"] = l => l.LastName,
        ["companyName"] = l => l.CompanyName,
        ["score"] = l => l.Score,
        ["status"] = l => l.Status,
        ["source"] = l => l.Source
    };

    private static readonly Expression<Func<Lead, LeadDto>> ToDto = l => new LeadDto(
        l.Id, l.FirstName, l.LastName, l.Email, l.Phone, l.CompanyName, l.JobTitle, l.Source, l.Industry, l.Location,
        l.Status, l.Score,
        l.Owner == null ? null : new PersonDto(l.Owner.UserId, l.Owner.User.FirstName + " " + l.Owner.User.LastName),
        l.Description, l.CreatedAt, l.UpdatedAt, l.ConvertedAt, l.ConvertedContactId, l.ConvertedCompanyId,
        l.ConvertedDealId, l.Version);

    public Task<PagedResult<LeadDto>> ListAsync(LeadListQuery query, CancellationToken ct) =>
        Sorts.Apply(Filter(query), query.Sort).ThenBy(l => l.Id).Select(ToDto).ToPagedAsync(query, ct);

    public async Task<LeadDto> GetAsync(Guid id, CancellationToken ct) =>
        await access.Leads().AsNoTracking().Where(l => l.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Lead");

    public async Task<LeadDto> CreateAsync(CreateLeadRequest request, CancellationToken ct)
    {
        if (!request.AllowDuplicate)
        {
            var matches = await FindDuplicatesAsync(request.Email, request.Phone, null, ct);
            if (matches.Count > 0)
                throw new ConflictException("A lead with the same email or phone already exists.", "duplicate", matches);
        }

        var lead = new Lead { FirstName = "", LastName = "" };
        Apply(lead, request);
        // Someone who hands out leads may leave a new one unassigned, for a workflow or a colleague to pick up.
        lead.OwnerId = request.OwnerId is null && work.Can(Permission.AssignLead)
            ? null
            : await access.ResolveNewOwnerAsync(request.OwnerId, Permission.AssignLead, ct);
        db.Leads.Add(lead);

        events.Raise(CrmEventType.LeadCreated, RecordType.Lead, lead.Id);
        NotifyAssigned(lead);
        await db.SaveChangesAsync(ct);
        return await GetAsync(lead.Id, ct);
    }

    public async Task<LeadDto> UpdateAsync(Guid id, UpdateLeadRequest request, CancellationToken ct)
    {
        var lead = await FindEditableAsync(id, request.Version, ct);
        Apply(lead, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<LeadDto> ChangeStatusAsync(Guid id, ChangeLeadStatusRequest request, CancellationToken ct)
    {
        var lead = await FindEditableAsync(id, request.Version, ct);
        ChangeStatus(lead, request.Status);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<LeadDto> AssignAsync(Guid id, AssignRequest request, CancellationToken ct)
    {
        var lead = await FindEditableAsync(id, request.Version, ct);
        if (request.OwnerId is { } owner) await access.EnsureActiveMemberAsync(owner, ct);
        Assign(lead, request.OwnerId);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken ct)
    {
        var lead = await access.Leads().FindOrThrowAsync(id, "Lead", ct);
        lead.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Applies one change to many leads in a single transaction. Converted leads are skipped, not failed.</summary>
    public async Task<BulkResult> BulkUpdateAsync(BulkUpdateLeadsRequest request, CancellationToken ct)
    {
        if (request.OwnerId is not null) work.Require(Permission.AssignLead);
        if (request.Archive) work.Require(Permission.DeleteLead);
        if (request.Status == LeadStatus.Converted)
            throw new DomainException("Convert leads one at a time, so each gets the right contact and company.");
        if (request.OwnerId is { } owner) await access.EnsureActiveMemberAsync(owner, ct);

        var ids = request.Ids.Distinct().ToList();
        var leads = await access.Leads()
            .Where(l => ids.Contains(l.Id) && l.Status != LeadStatus.Converted).ToListAsync(ct);
        foreach (var lead in leads)
        {
            if (request.Status is { } status) ChangeStatus(lead, status);
            if (request.OwnerId is not null) Assign(lead, request.OwnerId);
            if (request.Archive) lead.DeletedAt = clock.GetUtcNow();
        }
        await db.SaveChangesAsync(ct);
        return new BulkResult(leads.Count, ids.Count - leads.Count);
    }

    /// <summary>
    /// Looks across the whole organization, so two representatives do not work the same person. Leads the caller
    /// cannot see are reported without their details.
    /// </summary>
    public async Task<IReadOnlyList<DuplicateMatch>> FindDuplicatesAsync(
        string? email, string? phone, Guid? excludeId, CancellationToken ct)
    {
        var cleanEmail = Text.CleanEmail(email);
        var cleanPhone = Text.Clean(phone);
        if (cleanEmail is null && cleanPhone is null) return [];

        var matches = await db.Leads.AsNoTracking()
            .Where(l => l.Id != excludeId
                && ((cleanEmail != null && l.Email == cleanEmail) || (cleanPhone != null && l.Phone == cleanPhone)))
            .OrderBy(l => l.CreatedAt).Take(5)
            .Select(l => new { l.Id, l.FirstName, l.LastName, l.Email, l.Phone, l.OwnerId })
            .ToListAsync(ct);

        var seesAll = work.Can(Permission.ViewAllLeads);
        return matches.Select(m =>
        {
            var matchedOn = cleanEmail is not null && m.Email == cleanEmail ? "email" : "phone";
            return seesAll || m.OwnerId == work.UserId
                ? new DuplicateMatch(m.Id, $"{m.FirstName} {m.LastName}", m.Email, m.Phone, matchedOn)
                : new DuplicateMatch(Guid.Empty, "A lead owned by a colleague", null, null, matchedOn);
        }).ToList();
    }

    public async Task<FileContent> ExportAsync(LeadListQuery query, CancellationToken ct)
    {
        var leads = await Sorts.Apply(Filter(query), query.Sort).ThenBy(l => l.Id)
            .Take(MaxExportRows).Select(ToDto).ToListAsync(ct);
        return Csv.Write("leads.csv",
            ["First name", "Last name", "Email", "Phone", "Company", "Job title", "Source", "Industry", "Location",
                "Status", "Score", "Owner", "Description", "Created"],
            leads.Select(l => new object?[]
            {
                l.FirstName, l.LastName, l.Email, l.Phone, l.CompanyName, l.JobTitle, l.Source.ToString(), l.Industry,
                l.Location, l.Status.ToString(), l.Score, l.Owner?.Name, l.Description, l.CreatedAt
            }));
    }

    private IQueryable<Lead> Filter(LeadListQuery q)
    {
        var industry = Text.Clean(q.Industry);
        return access.Leads().AsNoTracking()
            .MatchingSearch(q.Search)
            .WhereIf(q.Status is { Length: > 0 }, l => q.Status!.Contains(l.Status))
            .WhereIf(q.Source is not null, l => l.Source == q.Source)
            .WhereIf(q.OwnerId is not null, l => l.OwnerId == q.OwnerId)
            .WhereIf(q.Unassigned, l => l.OwnerId == null)
            .WhereIf(industry is not null, l => l.Industry == industry)
            .WhereIf(q.MinScore is not null, l => l.Score >= q.MinScore)
            .WhereIf(q.MaxScore is not null, l => l.Score <= q.MaxScore)
            .WhereIf(q.CreatedFrom is not null, l => l.CreatedAt >= q.CreatedFrom)
            .WhereIf(q.CreatedTo is not null, l => l.CreatedAt < q.CreatedTo);
    }

    private async Task<Lead> FindEditableAsync(Guid id, uint version, CancellationToken ct)
    {
        var lead = await access.Leads().FindOrThrowAsync(id, "Lead", ct);
        lead.EnsureVersion(version);
        lead.EnsureNotConverted();
        return lead;
    }

    private static void Apply(Lead lead, ILeadFields fields)
    {
        lead.FirstName = fields.FirstName.Trim();
        lead.LastName = fields.LastName.Trim();
        lead.Email = Text.CleanEmail(fields.Email);
        lead.Phone = Text.Clean(fields.Phone);
        lead.CompanyName = Text.Clean(fields.CompanyName);
        lead.JobTitle = Text.Clean(fields.JobTitle);
        lead.Source = fields.Source;
        lead.Industry = Text.Clean(fields.Industry);
        lead.Location = Text.Clean(fields.Location);
        lead.Score = fields.Score;
        lead.Description = Text.Clean(fields.Description);
    }

    private void ChangeStatus(Lead lead, LeadStatus status)
    {
        if (lead.Status == status) return;
        lead.ChangeStatus(status, clock.GetUtcNow());
        events.Raise(CrmEventType.LeadStatusChanged, RecordType.Lead, lead.Id);
    }

    private void Assign(Lead lead, Guid? ownerId)
    {
        if (lead.OwnerId == ownerId) return;
        lead.OwnerId = ownerId;
        if (ownerId is null) return;
        events.Raise(CrmEventType.LeadAssigned, RecordType.Lead, lead.Id);
        NotifyAssigned(lead);
    }

    private void NotifyAssigned(Lead lead) => notifier.Notify(
        lead.OwnerId, NotificationType.LeadAssigned, $"{lead.FullName} was assigned to you", lead.CompanyName,
        RecordType.Lead, lead.Id);
}

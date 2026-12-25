using Microsoft.EntityFrameworkCore;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Common;

/// <summary>
/// The only place that decides which records a member can see inside their organization. Services start their
/// queries here, so a record outside the member's reach behaves exactly like one that does not exist.
/// </summary>
public class RecordAccess(IAppDbContext db, WorkContext work)
{
    public IQueryable<Lead> Leads()
    {
        if (work.Can(Permission.ViewAllLeads)) return db.Leads;
        if (!work.Can(Permission.ViewOwnLeads)) return db.Leads.Where(_ => false);
        var me = work.RequiredUserId;
        return db.Leads.Where(l => l.OwnerId == me);
    }

    public IQueryable<Deal> Deals()
    {
        if (work.Can(Permission.ViewAllDeals)) return db.Deals;
        if (!work.Can(Permission.ViewOwnDeals)) return db.Deals.Where(_ => false);
        var me = work.RequiredUserId;
        return db.Deals.Where(d => d.OwnerId == me);
    }

    public IQueryable<Contact> Contacts() =>
        work.Can(Permission.ViewCustomers) ? db.Contacts : db.Contacts.Where(_ => false);

    public IQueryable<Company> Companies() =>
        work.Can(Permission.ViewCustomers) ? db.Companies : db.Companies.Where(_ => false);

    public IQueryable<CrmTask> Tasks()
    {
        if (work.Can(Permission.ViewAllTasks)) return db.Tasks;
        var me = work.RequiredUserId;
        return db.Tasks.Where(t => t.AssigneeId == me || t.CreatedById == me);
    }

    public IQueryable<Activity> Activities()
    {
        var me = work.RequiredUserId;
        bool allLeads = work.Can(Permission.ViewAllLeads), ownLeads = work.Can(Permission.ViewOwnLeads);
        bool allDeals = work.Can(Permission.ViewAllDeals), ownDeals = work.Can(Permission.ViewOwnDeals);
        return db.Activities.Where(a => a.CreatedById == me
            || ((a.LeadId == null || allLeads || (ownLeads && a.Lead!.OwnerId == me))
                && (a.DealId == null || allDeals || (ownDeals && a.Deal!.OwnerId == me))));
    }

    public IQueryable<Note> Notes()
    {
        var me = work.RequiredUserId;
        bool allLeads = work.Can(Permission.ViewAllLeads), ownLeads = work.Can(Permission.ViewOwnLeads);
        bool allDeals = work.Can(Permission.ViewAllDeals), ownDeals = work.Can(Permission.ViewOwnDeals);
        return db.Notes.Where(n => n.CreatedById == me
            || ((n.LeadId == null || allLeads || (ownLeads && n.Lead!.OwnerId == me))
                && (n.DealId == null || allDeals || (ownDeals && n.Deal!.OwnerId == me))));
    }

    /// <summary>Rejects links to records that do not exist, or that the member cannot see.</summary>
    public async Task EnsureLinksVisibleAsync(ILinkedRecord links, CancellationToken ct)
    {
        if (links.LeadId is { } lead && !await Leads().AnyAsync(x => x.Id == lead, ct)) throw new NotFoundException("Lead");
        if (links.DealId is { } deal && !await Deals().AnyAsync(x => x.Id == deal, ct)) throw new NotFoundException("Deal");
        await EnsureCustomerVisibleAsync(links.ContactId, links.CompanyId, ct);
    }

    public async Task EnsureCustomerVisibleAsync(Guid? contactId, Guid? companyId, CancellationToken ct)
    {
        if (contactId is { } contact && !await Contacts().AnyAsync(x => x.Id == contact, ct))
            throw new NotFoundException("Contact");
        if (companyId is { } company && !await Companies().AnyAsync(x => x.Id == company, ct))
            throw new NotFoundException("Company");
    }

    public async Task EnsureActiveMemberAsync(Guid userId, CancellationToken ct)
    {
        if (!await db.Memberships.AnyAsync(m => m.UserId == userId && m.IsActive, ct))
            throw new DomainException("Choose an active member of this organization.");
    }

    /// <summary>
    /// Decides the owner of a new record. It defaults to the creator; giving it to someone else, or to nobody,
    /// needs the assign permission.
    /// </summary>
    public async Task<Guid?> ResolveNewOwnerAsync(Guid? requested, Permission assignPermission, CancellationToken ct)
    {
        if (requested is null || requested == work.UserId) return work.RequiredUserId;
        work.Require(assignPermission);
        await EnsureActiveMemberAsync(requested.Value, ct);
        return requested;
    }
}

using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Leads;

/// <summary>Turns a qualified lead into a contact, and optionally a company and a deal, as one transaction.</summary>
public class LeadConversionService(
    IAppDbContext db, RecordAccess access, WorkContext work, EventRecorder events, TimeProvider clock)
{
    public async Task<ConvertLeadResult> ConvertAsync(Guid id, ConvertLeadRequest request, CancellationToken ct)
    {
        work.Require(Permission.CreateCustomer);
        if (request.CreateDeal) work.Require(Permission.CreateDeal);

        var lead = await access.Leads().FindOrThrowAsync(id, "Lead", ct);
        lead.EnsureVersion(request.Version);
        await access.EnsureCustomerVisibleAsync(request.ExistingContactId, request.ExistingCompanyId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var ownerId = lead.OwnerId ?? work.RequiredUserId;

        var companyId = ResolveCompany(lead, request, ownerId);
        var contactId = await ResolveContactAsync(lead, request, companyId, ownerId, ct);
        var dealId = request.CreateDeal
            ? await CreateDealAsync(request, contactId, companyId, ownerId, now, ct)
            : (Guid?)null;

        lead.MarkConverted(contactId, companyId, dealId, now);
        events.Raise(CrmEventType.LeadStatusChanged, RecordType.Lead, lead.Id);
        await db.SaveChangesAsync(ct);

        // The conversation so far follows the person into their contact and deal timelines.
        await db.Activities.Where(a => a.LeadId == id).ExecuteUpdateAsync(s => s
            .SetProperty(a => a.ContactId, a => a.ContactId ?? contactId).SetProperty(a => a.DealId, a => a.DealId ?? dealId), ct);
        await db.Notes.Where(n => n.LeadId == id).ExecuteUpdateAsync(s => s
            .SetProperty(n => n.ContactId, n => n.ContactId ?? contactId).SetProperty(n => n.DealId, n => n.DealId ?? dealId), ct);
        await db.Tasks.Where(t => t.LeadId == id).ExecuteUpdateAsync(s => s
            .SetProperty(t => t.ContactId, t => t.ContactId ?? contactId).SetProperty(t => t.DealId, t => t.DealId ?? dealId), ct);

        await transaction.CommitAsync(ct);
        return new ConvertLeadResult(contactId, companyId, dealId);
    }

    private Guid? ResolveCompany(Lead lead, ConvertLeadRequest request, Guid ownerId)
    {
        if (request.ExistingCompanyId is not null || !request.CreateCompany) return request.ExistingCompanyId;
        if (lead.CompanyName is null) throw new DomainException("Add a company name to the lead before creating a company.");

        var company = new Company { Name = lead.CompanyName, Industry = lead.Industry, OwnerId = ownerId };
        db.Companies.Add(company);
        return company.Id;
    }

    private async Task<Guid> ResolveContactAsync(
        Lead lead, ConvertLeadRequest request, Guid? companyId, Guid ownerId, CancellationToken ct)
    {
        if (request.ExistingContactId is { } existingId)
        {
            var existing = await db.Contacts.FirstAsync(c => c.Id == existingId, ct);
            existing.CompanyId ??= companyId;
            return existingId;
        }

        var contact = new Contact
        {
            FirstName = lead.FirstName,
            LastName = lead.LastName,
            Email = lead.Email,
            Phone = lead.Phone,
            JobTitle = lead.JobTitle,
            CompanyId = companyId,
            OwnerId = ownerId
        };
        db.Contacts.Add(contact);
        return contact.Id;
    }

    private async Task<Guid> CreateDealAsync(
        ConvertLeadRequest request, Guid contactId, Guid? companyId, Guid ownerId, DateTimeOffset now, CancellationToken ct)
    {
        var currency = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Currency).FirstAsync(ct);
        var firstStage = await db.PipelineStages
            .Where(s => s.Pipeline.IsDefault).OrderBy(s => s.Position).FirstAsync(ct);

        var deal = new Deal
        {
            Name = request.DealName!.Trim(),
            ContactId = contactId,
            CompanyId = companyId,
            OwnerId = ownerId,
            ExpectedCloseDate = request.ExpectedCloseDate,
            BoardPosition = now.ToUnixTimeMilliseconds()
        };
        deal.SetValue(request.DealValue, currency, 1m);
        deal.MoveTo(firstStage, work.UserId, now);
        db.Deals.Add(deal);
        events.Raise(CrmEventType.DealCreated, RecordType.Deal, deal.Id);
        return deal.Id;
    }
}

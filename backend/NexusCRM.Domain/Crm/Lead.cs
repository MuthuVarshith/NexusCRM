using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Domain.Crm;

public enum LeadStatus { New, Contacted, Qualified, Unqualified, Converted }

public enum LeadSource { Website, Referral, ColdCall, EmailCampaign, SocialMedia, Event, Partner, Advertisement, Import, Other }

public class Lead : CrmRecord
{
    public const int MaxScore = 100;

    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public LeadSource Source { get; set; } = LeadSource.Other;
    public string? Industry { get; set; }
    public string? Location { get; set; }
    public LeadStatus Status { get; private set; } = LeadStatus.New;
    public int Score { get; set; }
    public Guid? OwnerId { get; set; }
    public TenantMembership? Owner { get; set; }
    public string? Description { get; set; }

    public DateTimeOffset? QualifiedAt { get; private set; }
    public DateTimeOffset? ConvertedAt { get; private set; }
    public Guid? ConvertedContactId { get; private set; }
    public Guid? ConvertedCompanyId { get; private set; }
    public Guid? ConvertedDealId { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public void ChangeStatus(LeadStatus status, DateTimeOffset now)
    {
        if (status == Status) return;
        EnsureNotConverted();
        if (status == LeadStatus.Converted)
            throw new DomainException("Convert the lead to mark it as converted.");

        Status = status;
        if (status == LeadStatus.Qualified) QualifiedAt ??= now;
    }

    public void MarkConverted(Guid contactId, Guid? companyId, Guid? dealId, DateTimeOffset now)
    {
        EnsureNotConverted();
        if (Status != LeadStatus.Qualified)
            throw new DomainException("Only a qualified lead can be converted.");

        Status = LeadStatus.Converted;
        ConvertedAt = now;
        ConvertedContactId = contactId;
        ConvertedCompanyId = companyId;
        ConvertedDealId = dealId;
    }

    public void EnsureNotConverted()
    {
        if (Status == LeadStatus.Converted)
            throw new DomainException("This lead has been converted and can no longer be changed.");
    }
}

using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Domain.Crm;

public class Address
{
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

public class Company : CrmRecord
{
    public required string Name { get; set; }
    public string? Website { get; set; }
    public string? Industry { get; set; }
    public int? EmployeeCount { get; set; }
    public decimal? AnnualRevenue { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public Address Address { get; set; } = new();
    public Guid? OwnerId { get; set; }
    public TenantMembership? Owner { get; set; }
    public string? Description { get; set; }
    public List<Contact> Contacts { get; } = [];
    public List<Deal> Deals { get; } = [];
}

public class Contact : CrmRecord
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? JobTitle { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Address Address { get; set; } = new();
    public Guid? OwnerId { get; set; }
    public TenantMembership? Owner { get; set; }
    public List<ContactTag> Tags { get; } = [];
    public List<Deal> Deals { get; } = [];

    public string FullName => $"{FirstName} {LastName}";
}

public class Tag : TenantEntity
{
    public required string Name { get; set; }
}

public class ContactTag : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ContactId { get; set; }
    public Contact Contact { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

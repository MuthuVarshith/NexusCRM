namespace NexusCRM.Domain.Common;

/// <summary>The CRM records that activities, notes, tasks and workflow events can point at.</summary>
public enum RecordType
{
    Lead,
    Contact,
    Company,
    Deal,
    Task
}

/// <summary>Something that can be linked to a lead, contact, company or deal.</summary>
public interface ILinkedRecord
{
    Guid? LeadId { get; set; }
    Guid? ContactId { get; set; }
    Guid? CompanyId { get; set; }
    Guid? DealId { get; set; }
}

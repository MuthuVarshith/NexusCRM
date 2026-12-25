using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Infrastructure.Persistence.Configurations;

internal class CustomerConfiguration : IEntityTypeConfiguration<Lead>, IEntityTypeConfiguration<Company>,
    IEntityTypeConfiguration<Contact>, IEntityTypeConfiguration<Tag>, IEntityTypeConfiguration<ContactTag>
{
    public void Configure(EntityTypeBuilder<Lead> b)
    {
        b.ToTable("leads", t => t.HasCheckConstraint("ck_leads_score", "score BETWEEN 0 AND 100"));
        b.HasTenantKey();
        b.Property(x => x.FirstName).HasMaxLength(100);
        b.Property(x => x.LastName).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(4000);
        b.HasMemberReference(x => x.Owner, nameof(Lead.OwnerId));
        b.HasIndex(x => new { x.TenantId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.OwnerId, x.Status });
        b.HasIndex(x => new { x.TenantId, x.Status });
        b.HasIndex(x => new { x.TenantId, x.Email });
        b.HasIndex(x => new { x.TenantId, x.Phone });
        b.HasSearchText("first_name", "last_name", "email", "phone", "company_name");
    }

    public void Configure(EntityTypeBuilder<Company> b)
    {
        b.ToTable("companies");
        b.HasTenantKey();
        b.ComplexProperty(x => x.Address);
        b.Property(x => x.Description).HasMaxLength(4000);
        b.HasMemberReference(x => x.Owner, nameof(Company.OwnerId));
        b.HasIndex(x => new { x.TenantId, x.Name });
        b.HasSearchText("name", "website", "industry", "email");
    }

    public void Configure(EntityTypeBuilder<Contact> b)
    {
        b.ToTable("contacts");
        b.HasTenantKey();
        b.ComplexProperty(x => x.Address);
        b.HasTenantReference(x => x.Company, nameof(Contact.CompanyId), c => c.Contacts);
        b.HasMemberReference(x => x.Owner, nameof(Contact.OwnerId));
        b.HasIndex(x => new { x.TenantId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.Email });
        b.HasIndex(x => new { x.TenantId, x.Phone });
        b.HasSearchText("first_name", "last_name", "email", "phone", "job_title");
    }

    public void Configure(EntityTypeBuilder<Tag> b)
    {
        b.ToTable("tags");
        b.HasTenantKey();
        b.Property(x => x.Name).HasMaxLength(50);
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }

    public void Configure(EntityTypeBuilder<ContactTag> b)
    {
        b.ToTable("contact_tags");
        b.HasKey(x => new { x.ContactId, x.TagId });
        b.HasTenantReference(x => x.Contact, nameof(ContactTag.ContactId), c => c.Tags);
        b.HasTenantReference(x => x.Tag, nameof(ContactTag.TagId));
    }
}

internal class DealConfiguration : IEntityTypeConfiguration<Pipeline>, IEntityTypeConfiguration<PipelineStage>,
    IEntityTypeConfiguration<Deal>, IEntityTypeConfiguration<DealStageHistory>
{
    public void Configure(EntityTypeBuilder<Pipeline> b)
    {
        b.ToTable("pipelines");
        b.HasTenantKey();
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.TenantId).IsUnique().HasFilter("is_default").HasDatabaseName("ix_pipelines_one_default");
    }

    public void Configure(EntityTypeBuilder<PipelineStage> b)
    {
        b.ToTable("pipeline_stages", t => t.HasCheckConstraint("ck_pipeline_stages_probability", "probability BETWEEN 0 AND 100"));
        b.HasTenantKey();
        b.Property(x => x.Name).HasMaxLength(60);
        b.HasTenantReference(x => x.Pipeline, nameof(PipelineStage.PipelineId), p => p.Stages);
    }

    public void Configure(EntityTypeBuilder<Deal> b)
    {
        b.ToTable("deals", t =>
        {
            t.HasCheckConstraint("ck_deals_value", "value >= 0 AND exchange_rate > 0");
            t.HasCheckConstraint("ck_deals_probability", "probability BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_deals_closed", "(status = 'Open') = (closed_at IS NULL)");
        });
        b.HasTenantKey();
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
        b.Property(x => x.ExchangeRate).HasPrecision(18, 8);
        b.Property(x => x.LostReason).HasMaxLength(500);
        b.Property(x => x.Description).HasMaxLength(4000);
        b.HasTenantReference(x => x.Company, nameof(Deal.CompanyId), c => c.Deals);
        b.HasTenantReference(x => x.Contact, nameof(Deal.ContactId), c => c.Deals);
        b.HasTenantReference(x => x.Pipeline, nameof(Deal.PipelineId));
        b.HasTenantReference(x => x.Stage, nameof(Deal.StageId));
        b.HasMemberReference(x => x.Owner, nameof(Deal.OwnerId));
        b.HasIndex(x => new { x.TenantId, x.PipelineId, x.StageId, x.BoardPosition });
        b.HasIndex(x => new { x.TenantId, x.OwnerId, x.Status });
        b.HasIndex(x => new { x.TenantId, x.Status, x.ClosedAt });
        b.HasIndex(x => new { x.TenantId, x.CreatedAt });
        b.HasSearchText("name", "description");
    }

    public void Configure(EntityTypeBuilder<DealStageHistory> b)
    {
        b.ToTable("deal_stage_history");
        b.HasTenantReference(x => x.Deal, nameof(Domain.Crm.DealStageHistory.DealId), d => d.StageHistory);
        b.HasTenantReference(x => x.FromStage, nameof(Domain.Crm.DealStageHistory.FromStageId));
        b.HasTenantReference(x => x.ToStage, nameof(Domain.Crm.DealStageHistory.ToStageId));
        b.HasMemberReference(x => x.ChangedBy, nameof(Domain.Crm.DealStageHistory.ChangedById));
        b.HasIndex(x => new { x.TenantId, x.ChangedAt });
    }
}

internal class EngagementConfiguration : IEntityTypeConfiguration<Activity>, IEntityTypeConfiguration<Note>,
    IEntityTypeConfiguration<CrmTask>
{
    public void Configure(EntityTypeBuilder<Activity> b)
    {
        b.ToTable("activities");
        b.HasTenantReference(x => x.Lead, nameof(Activity.LeadId));
        b.HasTenantReference(x => x.Contact, nameof(Activity.ContactId));
        b.HasTenantReference(x => x.Company, nameof(Activity.CompanyId));
        b.HasTenantReference(x => x.Deal, nameof(Activity.DealId));
        b.HasMemberReference(x => x.CreatedBy, nameof(Activity.CreatedById));
        b.HasRecordLinks();
        b.Property(x => x.Details).HasMaxLength(10_000);
        b.HasIndex(x => new { x.TenantId, x.OccurredAt });
        b.HasSearchText("subject", "details");
    }

    public void Configure(EntityTypeBuilder<Note> b)
    {
        b.ToTable("notes");
        b.HasTenantReference(x => x.Lead, nameof(Note.LeadId));
        b.HasTenantReference(x => x.Contact, nameof(Note.ContactId));
        b.HasTenantReference(x => x.Company, nameof(Note.CompanyId));
        b.HasTenantReference(x => x.Deal, nameof(Note.DealId));
        b.HasMemberReference(x => x.CreatedBy, nameof(Note.CreatedById));
        b.HasRecordLinks();
        b.Property(x => x.Body).HasMaxLength(10_000);
        b.HasIndex(x => new { x.TenantId, x.CreatedAt });
        b.HasSearchText("body");
    }

    public void Configure(EntityTypeBuilder<CrmTask> b)
    {
        b.ToTable("tasks");
        b.HasTenantReference(x => x.Lead, nameof(CrmTask.LeadId));
        b.HasTenantReference(x => x.Contact, nameof(CrmTask.ContactId));
        b.HasTenantReference(x => x.Company, nameof(CrmTask.CompanyId));
        b.HasTenantReference(x => x.Deal, nameof(CrmTask.DealId));
        b.HasMemberReference(x => x.Assignee, nameof(CrmTask.AssigneeId));
        b.HasMemberReference(null, nameof(CrmTask.CreatedById));
        b.HasRecordLinks();
        b.Property(x => x.Description).HasMaxLength(4000);
        // Stored as a number so that sorting by priority means something.
        b.Property(x => x.Priority).HasConversion<int>();
        b.HasIndex(x => new { x.TenantId, x.AssigneeId, x.CompletedAt, x.DueAt });
        b.HasIndex(x => new { x.TenantId, x.DueAt }).HasFilter("completed_at IS NULL AND deleted_at IS NULL");
        b.HasSearchText("title", "description");
    }
}

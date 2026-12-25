using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Infrastructure.Persistence.Configurations;

internal class AutomationConfiguration : IEntityTypeConfiguration<Workflow>, IEntityTypeConfiguration<WorkflowExecution>,
    IEntityTypeConfiguration<OutboxEvent>, IEntityTypeConfiguration<EmailMessage>, IEntityTypeConfiguration<Notification>,
    IEntityTypeConfiguration<AuditLog>
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public void Configure(EntityTypeBuilder<Workflow> b)
    {
        b.ToTable("workflows");
        b.HasTenantKey();
        b.Property(x => x.Name).HasMaxLength(120);
        b.Property(x => x.Description).HasMaxLength(500);
        // jsonb: definitions are always read and written whole, and their shape differs per action.
        IsJson(b.Property(x => x.Conditions));
        IsJson(b.Property(x => x.Actions));
        b.HasMemberReference(x => x.CreatedBy, nameof(Workflow.CreatedById));
        b.HasIndex(x => new { x.TenantId, x.Trigger }).HasFilter("is_active AND deleted_at IS NULL");
    }

    public void Configure(EntityTypeBuilder<WorkflowExecution> b)
    {
        b.ToTable("workflow_executions");
        b.HasTenantReference(x => x.Workflow, nameof(WorkflowExecution.WorkflowId));
        b.Property(x => x.Summary).HasMaxLength(2000);
        b.HasIndex(x => new { x.WorkflowId, x.EventId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.WorkflowId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.NextAttemptAt }).HasFilter("status = 'Pending'");
    }

    public void Configure(EntityTypeBuilder<OutboxEvent> b)
    {
        b.ToTable("outbox_events");
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.HasIndex(x => x.NextAttemptAt).HasFilter("processed_at IS NULL");
    }

    public void Configure(EntityTypeBuilder<EmailMessage> b)
    {
        b.ToTable("email_messages");
        b.Property(x => x.HtmlBody).HasColumnType("text");
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.HasIndex(x => x.NextAttemptAt).HasFilter("sent_at IS NULL");
    }

    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.HasMemberReference(null, nameof(Notification.UserId));
        b.HasIndex(x => new { x.TenantId, x.UserId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.UserId }).HasFilter("read_at IS NULL").HasDatabaseName("ix_notifications_unread");
    }

    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Metadata).HasColumnType("jsonb");
        b.Property(x => x.Action).HasMaxLength(40);
        b.Property(x => x.EntityType).HasMaxLength(40);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.HasIndex(x => new { x.TenantId, x.OccurredAt });
        b.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
    }

    private static void IsJson<T>(PropertyBuilder<List<T>> property) => property.HasColumnType("jsonb").HasConversion(
        value => JsonSerializer.Serialize(value, Json),
        json => JsonSerializer.Deserialize<List<T>>(json, Json)!,
        new ValueComparer<List<T>>(
            (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
            value => JsonSerializer.Serialize(value, Json).GetHashCode(),
            value => JsonSerializer.Deserialize<List<T>>(JsonSerializer.Serialize(value, Json), Json)!));
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Application.Common;

/// <summary>
/// The database as the application sees it. Tenant-owned sets are already filtered to the active organization.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<UserSession> Sessions { get; }
    DbSet<Tenant> Tenants { get; }
    DbSet<TenantMembership> Memberships { get; }
    DbSet<RolePermissionOverride> RolePermissionOverrides { get; }
    DbSet<Invitation> Invitations { get; }
    DbSet<Team> Teams { get; }
    DbSet<TeamMember> TeamMembers { get; }
    DbSet<Lead> Leads { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<Company> Companies { get; }
    DbSet<Tag> Tags { get; }
    DbSet<ContactTag> ContactTags { get; }
    DbSet<Pipeline> Pipelines { get; }
    DbSet<PipelineStage> PipelineStages { get; }
    DbSet<Deal> Deals { get; }
    DbSet<DealStageHistory> DealStageHistory { get; }
    DbSet<Activity> Activities { get; }
    DbSet<Note> Notes { get; }
    DbSet<CrmTask> Tasks { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<Workflow> Workflows { get; }
    DbSet<WorkflowExecution> WorkflowExecutions { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<OutboxEvent> OutboxEvents { get; }
    DbSet<EmailMessage> EmailMessages { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Runs work inside its own DI scope with a fixed organization, for jobs and cross-organization flows.</summary>
public interface ITenantScopeRunner
{
    Task<T> RunAsync<T>(Guid tenantId, Guid? userId, Func<IServiceProvider, Task<T>> work);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct);
}

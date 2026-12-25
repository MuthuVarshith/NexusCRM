using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Infrastructure.Persistence;

public class AppDbContext : IdentityUserContext<User, Guid>, IAppDbContext, IDataProtectionKeyContext
{
    private readonly WorkContext _work;

    public AppDbContext(DbContextOptions<AppDbContext> options, WorkContext work) : base(options)
    {
        _work = work;
        // New records get the active organization before EF Core starts tracking them, because the value is part of
        // the keys that relate records to each other.
        ChangeTracker.Tracking += (_, e) =>
        {
            if (e.Entry.Entity is ITenantOwned owned && owned.TenantId == Guid.Empty) owned.TenantId = CurrentTenantId;
        };
    }

    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantMembership> Memberships => Set<TenantMembership>();
    public DbSet<RolePermissionOverride> RolePermissionOverrides => Set<RolePermissionOverride>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ContactTag> ContactTags => Set<ContactTag>();
    public DbSet<Pipeline> Pipelines => Set<Pipeline>();
    public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealStageHistory> DealStageHistory => Set<DealStageHistory>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<CrmTask> Tasks => Set<CrmTask>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Workflow> Workflows => Set<Workflow>();
    public DbSet<WorkflowExecution> WorkflowExecutions => Set<WorkflowExecution>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>
    /// Read by the query filters each time a query runs. With no organization it matches nothing, so forgetting to
    /// set one hides data instead of leaking it.
    /// </summary>
    public Guid CurrentTenantId => _work.TenantId ?? Guid.Empty;

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        configuration.Properties<decimal>().HavePrecision(18, 2);
        configuration.Properties<string>().HaveMaxLength(300);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasPostgresExtension("pg_trgm");
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var type in builder.Model.GetEntityTypes().Select(t => t.ClrType).ToList())
        {
            // Ids are created in code. Without this, EF Core would take a new child with an id for an existing row.
            if (typeof(Entity).IsAssignableFrom(type)) builder.Entity(type).Property(nameof(Entity.Id)).ValueGeneratedNever();
            if (typeof(ITenantOwned).IsAssignableFrom(type))
                builder.Entity(type).HasQueryFilter(QueryFilters.Tenant, TenantFilter(type));
            if (typeof(ISoftDeletable).IsAssignableFrom(type))
                builder.Entity(type).HasQueryFilter(QueryFilters.SoftDelete, SoftDeleteFilter(type));
            if (typeof(IVersioned).IsAssignableFrom(type))
                builder.Entity(type).Property(nameof(IVersioned.Version)).IsRowVersion().HasColumnName("xmin").HasColumnType("xid");
        }
    }

    private LambdaExpression TenantFilter(Type type)
    {
        var record = Expression.Parameter(type, "e");
        return Expression.Lambda(
            Expression.Equal(
                Expression.Property(record, nameof(ITenantOwned.TenantId)),
                Expression.Property(Expression.Constant(this), nameof(CurrentTenantId))),
            record);
    }

    private static LambdaExpression SoftDeleteFilter(Type type)
    {
        var record = Expression.Parameter(type, "e");
        return Expression.Lambda(
            Expression.Equal(
                Expression.Property(record, nameof(ISoftDeletable.DeletedAt)),
                Expression.Constant(null, typeof(DateTimeOffset?))),
            record);
    }
}

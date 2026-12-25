using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Infrastructure.Persistence.Configurations;

internal static class ConfigurationExtensions
{
    /// <summary>The key that tenant-aware foreign keys point at.</summary>
    public static void HasTenantKey<T>(this EntityTypeBuilder<T> builder) where T : Entity, ITenantOwned
    {
        builder.HasAlternateKey(x => new { x.TenantId, x.Id });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>
    /// Foreign key on (tenant_id, x_id) instead of x_id alone. PostgreSQL itself then refuses to link a record to
    /// one that belongs to another organization, whatever the application does.
    /// </summary>
    public static void HasTenantReference<T, TPrincipal>(
        this EntityTypeBuilder<T> builder, Expression<Func<T, TPrincipal?>> navigation, string foreignKey,
        Expression<Func<TPrincipal, IEnumerable<T>?>>? inverse = null)
        where T : class, ITenantOwned
        where TPrincipal : Entity, ITenantOwned
    {
        builder.HasOne(navigation).WithMany(inverse)
            .HasForeignKey(nameof(ITenantOwned.TenantId), foreignKey)
            .HasPrincipalKey(nameof(ITenantOwned.TenantId), nameof(Entity.Id))
            .OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>References a person through their membership, so an owner is always a member of the same organization.</summary>
    public static void HasMemberReference<T>(
        this EntityTypeBuilder<T> builder, Expression<Func<T, TenantMembership?>>? navigation, string foreignKey)
        where T : class, ITenantOwned
    {
        (navigation is null ? builder.HasOne<TenantMembership>() : builder.HasOne(navigation)).WithMany()
            .HasForeignKey(nameof(ITenantOwned.TenantId), foreignKey)
            .HasPrincipalKey(nameof(TenantMembership.TenantId), nameof(TenantMembership.UserId))
            .OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>A generated text column with a trigram index, so "contains" searches do not scan the table.</summary>
    public static void HasSearchText<T>(this EntityTypeBuilder<T> builder, params string[] columns) where T : class
    {
        var sql = string.Join(" || ' ' || ", columns.Select(c => $"coalesce({c}, '')"));
        builder.Property<string>("SearchText").HasColumnType("text").HasComputedColumnSql(sql, stored: true);
        builder.HasIndex("SearchText").HasMethod("gin").HasOperators("gin_trgm_ops");
    }

    public static void HasRecordLinks<T>(this EntityTypeBuilder<T> builder) where T : class, ITenantOwned, ILinkedRecord
    {
        builder.HasIndex(nameof(ITenantOwned.TenantId), nameof(ILinkedRecord.LeadId));
        builder.HasIndex(nameof(ITenantOwned.TenantId), nameof(ILinkedRecord.ContactId));
        builder.HasIndex(nameof(ITenantOwned.TenantId), nameof(ILinkedRecord.CompanyId));
        builder.HasIndex(nameof(ITenantOwned.TenantId), nameof(ILinkedRecord.DealId));
    }
}

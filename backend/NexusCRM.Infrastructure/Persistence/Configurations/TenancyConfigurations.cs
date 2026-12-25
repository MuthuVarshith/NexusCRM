using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Infrastructure.Persistence.Configurations;

internal class TenancyConfiguration : IEntityTypeConfiguration<Tenant>, IEntityTypeConfiguration<TenantMembership>,
    IEntityTypeConfiguration<RolePermissionOverride>, IEntityTypeConfiguration<Invitation>,
    IEntityTypeConfiguration<Team>, IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.ToTable("tenants");
        b.Property(x => x.Name).HasMaxLength(120);
        b.Property(x => x.Slug).HasMaxLength(80);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
        b.HasIndex(x => x.Slug).IsUnique();
    }

    public void Configure(EntityTypeBuilder<TenantMembership> b)
    {
        b.ToTable("tenant_memberships");
        b.HasAlternateKey(x => new { x.TenantId, x.UserId });
        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<RolePermissionOverride> b)
    {
        b.ToTable("role_permission_overrides");
        b.HasTenantKey();
        b.HasIndex(x => new { x.TenantId, x.Role, x.Permission }).IsUnique();
    }

    public void Configure(EntityTypeBuilder<Invitation> b)
    {
        b.ToTable("invitations");
        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.InvitedBy).WithMany().HasForeignKey(x => x.InvitedById).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.TokenHash).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Email });
    }

    public void Configure(EntityTypeBuilder<Team> b)
    {
        b.ToTable("teams");
        b.HasTenantKey();
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }

    public void Configure(EntityTypeBuilder<TeamMember> b)
    {
        b.ToTable("team_members");
        b.HasTenantReference(x => x.Team, nameof(TeamMember.TeamId), t => t.Members);
        b.HasMemberReference(x => x.Member, nameof(TeamMember.UserId));
        b.HasIndex(x => new { x.TeamId, x.UserId }).IsUnique();
    }
}

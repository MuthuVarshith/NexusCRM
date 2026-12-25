using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Application.Organizations;

public record OrganizationDto(
    Guid Id, string Name, string Slug, string? Industry, string? Website, string Currency, string TimeZone, uint Version);

public record CreateOrganizationRequest(string Name, string? Industry, string Currency, string TimeZone);

public record UpdateOrganizationRequest(
    string Name, string? Industry, string? Website, string Currency, string TimeZone, uint Version);

public record RolePermissionsDto(TenantRole Role, IReadOnlyList<Permission> Permissions, bool IsEditable);

public record UpdateRolePermissionsRequest(IReadOnlyList<Permission> Permissions);

public class CreateOrganizationValidator : AbstractValidator<CreateOrganizationRequest>
{
    public CreateOrganizationValidator()
    {
        RuleFor(x => x.Name).RequiredText(120);
        RuleFor(x => x.Industry).OptionalText(100);
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.TimeZone).NotEmpty().Must(RegisterValidator.BeTimeZone).WithMessage("Choose a valid time zone.");
    }
}

public class UpdateOrganizationValidator : AbstractValidator<UpdateOrganizationRequest>
{
    public UpdateOrganizationValidator()
    {
        RuleFor(x => x.Name).RequiredText(120);
        RuleFor(x => x.Industry).OptionalText(100);
        RuleFor(x => x.Website).OptionalUrl();
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.TimeZone).NotEmpty().Must(RegisterValidator.BeTimeZone).WithMessage("Choose a valid time zone.");
    }
}

public class UpdateRolePermissionsValidator : AbstractValidator<UpdateRolePermissionsRequest>
{
    public UpdateRolePermissionsValidator()
    {
        RuleFor(x => x.Permissions).NotNull();
        RuleForEach(x => x.Permissions).IsInEnum();
    }
}

public class OrganizationService(IAppDbContext db, WorkContext work, SessionService sessions, ITenantScopeRunner scopes)
{
    /// <summary>Creates another organization for the signed-in user and switches to it.</summary>
    public async Task<Guid> CreateAsync(CreateOrganizationRequest request, CancellationToken ct)
    {
        var tenantId = Guid.CreateVersion7();
        var userId = work.RequiredUserId;
        await scopes.RunAsync(tenantId, userId, async services =>
        {
            await services.GetRequiredService<OrganizationProvisioner>().CreateAsync(
                tenantId, userId, request.Name, request.Industry, request.Currency, request.TimeZone, ct);
            return true;
        });
        await sessions.SwitchOrganizationAsync(tenantId, ct);
        return tenantId;
    }

    public Task<OrganizationDto> GetAsync(CancellationToken ct) =>
        db.Tenants.AsNoTracking().Where(t => t.Id == work.RequiredTenantId)
            .Select(t => new OrganizationDto(t.Id, t.Name, t.Slug, t.Industry, t.Website, t.Currency, t.TimeZone, t.Version))
            .FirstAsync(ct);

    public async Task<OrganizationDto> UpdateAsync(UpdateOrganizationRequest request, CancellationToken ct)
    {
        var tenant = await db.Tenants.FirstAsync(t => t.Id == work.RequiredTenantId, ct);
        tenant.EnsureVersion(request.Version);

        var currency = request.Currency.ToUpperInvariant();
        if (currency != tenant.Currency
            && await db.Deals.IgnoreQueryFilters([QueryFilters.SoftDelete]).AnyAsync(ct))
            throw new DomainException("The currency cannot change once deals exist, because their totals were recorded in it.");

        tenant.Name = request.Name.Trim();
        tenant.Industry = Text.Clean(request.Industry);
        tenant.Website = Text.Clean(request.Website);
        tenant.Currency = currency;
        tenant.TimeZone = request.TimeZone;
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public async Task<IReadOnlyList<RolePermissionsDto>> GetRolePermissionsAsync(CancellationToken ct)
    {
        var overrides = await db.RolePermissionOverrides.AsNoTracking().ToListAsync(ct);
        return Enum.GetValues<TenantRole>().Select(role => new RolePermissionsDto(
            role,
            RolePermissions.Effective(role, overrides.Where(o => o.Role == role).Select(o => (o.Permission, o.IsGranted)))
                .Order().ToList(),
            CanEdit(role))).ToList();
    }

    public async Task UpdateRolePermissionsAsync(TenantRole role, UpdateRolePermissionsRequest request, CancellationToken ct)
    {
        if (role == TenantRole.Owner) throw new DomainException("Owners always have every permission.");
        if (!CanEdit(role)) throw new ForbiddenException("You can only change permissions for roles below your own.");

        var wanted = request.Permissions.ToHashSet();
        if (!wanted.IsSubsetOf(work.Permissions))
            throw new ForbiddenException("You cannot grant a permission you don't have.");

        var defaults = RolePermissions.DefaultsFor(role);
        var existing = await db.RolePermissionOverrides.Where(o => o.Role == role).ToListAsync(ct);
        foreach (var permission in Enum.GetValues<Permission>())
        {
            var isGranted = wanted.Contains(permission);
            var current = existing.FirstOrDefault(o => o.Permission == permission);
            if (isGranted == defaults.Contains(permission))
            {
                if (current is not null) db.RolePermissionOverrides.Remove(current);
            }
            else if (current is not null)
            {
                current.IsGranted = isGranted;
            }
            else
            {
                db.RolePermissionOverrides.Add(new RolePermissionOverride { Role = role, Permission = permission, IsGranted = isGranted });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private bool CanEdit(TenantRole role) =>
        work.Can(Permission.ManageOrganization) && role != TenantRole.Owner && work.Role is { } mine && mine < role;
}

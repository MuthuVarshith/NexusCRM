using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Application.Organizations;

/// <summary>
/// Creates organizations with everything they need to be usable. Runs in a scope that already belongs to the new
/// organization, so the usual write checks apply to its first records too.
/// </summary>
public class OrganizationProvisioner(
    IAppDbContext db, UserManager<User> users, SessionService sessions, EmailQueue emails, WorkContext work)
{
    public async Task<SessionGrant> RegisterAsync(Guid tenantId, RegisterRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var email = request.Email.Trim().ToLowerInvariant();
        var user = new User
        {
            UserName = email,
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim()
        };
        (await users.CreateAsync(user, request.Password)).ThrowIfFailed();
        work.SetUser(user.Id, null);

        await CreateAsync(tenantId, user.Id, request.OrganizationName, null, null, request.TimeZone, ct);
        emails.VerifyEmail(email, user.FirstName, user.Id, await users.GenerateEmailConfirmationTokenAsync(user));
        var grant = await sessions.StartAsync(user.Id, tenantId, persistent: false, ct);
        await transaction.CommitAsync(ct);
        return grant;
    }

    public async Task CreateAsync(
        Guid tenantId, Guid ownerId, string name, string? industry, string? currency, string? timeZone, CancellationToken ct)
    {
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            Name = name.Trim(),
            Slug = Slugify(name) + "-" + tenantId.ToString("N")[^6..],
            Industry = Text.Clean(industry),
            Currency = currency?.ToUpperInvariant() ?? "USD",
            TimeZone = timeZone ?? "UTC"
        });
        db.Memberships.Add(new TenantMembership { TenantId = tenantId, UserId = ownerId, Role = TenantRole.Owner });
        db.Pipelines.Add(Pipeline.CreateDefault());
        db.Workflows.AddRange(StarterWorkflows.Create(ownerId));
        await db.SaveChangesAsync(ct);
    }

    private static string Slugify(string name)
    {
        var slug = string.Join('-', new string(name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length switch { 0 => "org", > 50 => slug[..50].TrimEnd('-'), _ => slug };
    }
}

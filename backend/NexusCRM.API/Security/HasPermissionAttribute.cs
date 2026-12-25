using Microsoft.AspNetCore.Authorization;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Security;

/// <summary>Requires an active organization and at least one of the listed permissions in it.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(params Permission[] anyOf)
    : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    public IReadOnlyList<Permission> AnyOf { get; } = anyOf;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}

/// <summary>Requires an active organization, without a particular permission.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InOrganizationAttribute : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}

/// <summary>
/// Decides from the work context, which was filled from the database for this request. Nothing in the cookie or the
/// request body takes part in the decision.
/// </summary>
public class PermissionHandler(WorkContext work) : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        foreach (var requirement in context.PendingRequirements.ToList())
        {
            var granted = requirement switch
            {
                HasPermissionAttribute permission => work.TenantId is not null && permission.AnyOf.Any(work.Can),
                InOrganizationAttribute => work.TenantId is not null,
                _ => false
            };
            if (granted) context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

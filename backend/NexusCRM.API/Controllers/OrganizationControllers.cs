using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Organizations;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

[Authorize]
public class OrganizationsController(OrganizationService organizations) : ApiController
{
    /// <summary>Creates another organization, with the caller as owner, and makes it the active one.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateOrganizationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new CreatedId(await organizations.CreateAsync(request, ct)));

    [HttpGet("current"), InOrganization]
    public Task<OrganizationDto> Get(CancellationToken ct) => organizations.GetAsync(ct);

    [HttpPut("current"), HasPermission(Permission.ManageOrganization)]
    public Task<OrganizationDto> Update(UpdateOrganizationRequest request, CancellationToken ct) => organizations.UpdateAsync(request, ct);

    [HttpGet("current/roles"), HasPermission(Permission.ManageOrganization, Permission.ManageUsers)]
    public Task<IReadOnlyList<RolePermissionsDto>> Roles(CancellationToken ct) => organizations.GetRolePermissionsAsync(ct);

    [HttpPut("current/roles/{role}"), HasPermission(Permission.ManageOrganization)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateRole(TenantRole role, UpdateRolePermissionsRequest request, CancellationToken ct)
    {
        await organizations.UpdateRolePermissionsAsync(role, request, ct);
        return NoContent();
    }
}

public class MembersController(MemberService members, InvitationService invitations) : ApiController
{
    [HttpGet, HasPermission(Permission.ManageUsers, Permission.ManageTeams)]
    public Task<IReadOnlyList<MemberDto>> List(CancellationToken ct) => members.ListAsync(ct);

    /// <summary>Active members, for owner and assignee pickers.</summary>
    [HttpGet("options"), InOrganization]
    public Task<IReadOnlyList<MemberOption>> Options(CancellationToken ct) => members.OptionsAsync(ct);

    [HttpPut("{userId:guid}"), HasPermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid userId, UpdateMemberRequest request, CancellationToken ct)
    {
        await members.UpdateAsync(userId, request, ct);
        return NoContent();
    }

    [HttpGet("invitations"), HasPermission(Permission.ManageUsers)]
    public Task<IReadOnlyList<InvitationDto>> Invitations(CancellationToken ct) => members.ListInvitationsAsync(ct);

    [HttpPost("invitations"), HasPermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Invite(InviteMemberRequest request, CancellationToken ct)
    {
        await invitations.InviteAsync(request, ct);
        return Accepted();
    }

    [HttpDelete("invitations/{id:guid}"), HasPermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeInvitation(Guid id, CancellationToken ct)
    {
        await invitations.RevokeAsync(id, ct);
        return NoContent();
    }
}

public class TeamsController(TeamService teams) : ApiController
{
    [HttpGet, InOrganization]
    public Task<IReadOnlyList<TeamDto>> List(CancellationToken ct) => teams.ListAsync(ct);

    [HttpPost, HasPermission(Permission.ManageTeams)]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveTeamRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new CreatedId(await teams.CreateAsync(request, ct)));

    [HttpPut("{id:guid}"), HasPermission(Permission.ManageTeams)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, SaveTeamRequest request, CancellationToken ct)
    {
        await teams.UpdateAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), HasPermission(Permission.ManageTeams)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await teams.DeleteAsync(id, ct);
        return NoContent();
    }
}

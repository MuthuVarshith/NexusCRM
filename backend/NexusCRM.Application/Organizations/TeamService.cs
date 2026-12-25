using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Application.Organizations;

public record TeamMemberDto(Guid UserId, string Name, bool IsLead);

public record TeamDto(Guid Id, string Name, string? Description, IReadOnlyList<TeamMemberDto> Members);

public record SaveTeamRequest(string Name, string? Description, IReadOnlyList<Guid> MemberIds, Guid? LeadId);

public class SaveTeamValidator : AbstractValidator<SaveTeamRequest>
{
    public SaveTeamValidator()
    {
        RuleFor(x => x.Name).RequiredText(100);
        RuleFor(x => x.Description).OptionalText(500);
        RuleFor(x => x.MemberIds).NotNull();
        RuleFor(x => x.LeadId).Must((team, lead) => lead is null || team.MemberIds?.Contains(lead.Value) == true)
            .WithMessage("The team lead must be a member of the team.");
    }
}

public class TeamService(IAppDbContext db)
{
    public async Task<IReadOnlyList<TeamDto>> ListAsync(CancellationToken ct) =>
        await db.Teams.AsNoTracking().OrderBy(t => t.Name)
            .Select(t => new TeamDto(t.Id, t.Name, t.Description, t.Members
                .OrderByDescending(m => m.IsLead).ThenBy(m => m.Member.User.FirstName)
                .Select(m => new TeamMemberDto(m.UserId, m.Member.User.FirstName + " " + m.Member.User.LastName, m.IsLead)).ToList()))
            .ToListAsync(ct);

    public async Task<Guid> CreateAsync(SaveTeamRequest request, CancellationToken ct)
    {
        var team = new Team { Name = "" };
        await ApplyAsync(team, request, ct);
        db.Teams.Add(team);
        await db.SaveChangesAsync(ct);
        return team.Id;
    }

    public async Task UpdateAsync(Guid id, SaveTeamRequest request, CancellationToken ct)
    {
        var team = await db.Teams.Include(t => t.Members).FindOrThrowAsync(id, "Team", ct);
        await ApplyAsync(team, request, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var team = await db.Teams.Include(t => t.Members).FindOrThrowAsync(id, "Team", ct);
        db.TeamMembers.RemoveRange(team.Members);
        db.Teams.Remove(team);
        await db.SaveChangesAsync(ct);
    }

    private async Task ApplyAsync(Team team, SaveTeamRequest request, CancellationToken ct)
    {
        var ids = request.MemberIds.Distinct().ToList();
        if (await db.Memberships.CountAsync(m => ids.Contains(m.UserId) && m.IsActive, ct) != ids.Count)
            throw new DomainException("Choose active members of this organization.");

        team.Name = request.Name.Trim();
        team.Description = Text.Clean(request.Description);
        foreach (var removed in team.Members.Where(m => !ids.Contains(m.UserId)).ToList()) team.Members.Remove(removed);
        foreach (var id in ids.Where(id => team.Members.All(m => m.UserId != id)))
            team.Members.Add(new TeamMember { TeamId = team.Id, UserId = id });
        foreach (var member in team.Members) member.IsLead = member.UserId == request.LeadId;
    }
}

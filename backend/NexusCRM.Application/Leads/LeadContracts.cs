using FluentValidation;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Leads;

public record LeadDto(
    Guid Id, string FirstName, string LastName, string? Email, string? Phone, string? CompanyName, string? JobTitle,
    LeadSource Source, string? Industry, string? Location, LeadStatus Status, int Score, PersonDto? Owner,
    string? Description, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? ConvertedAt,
    Guid? ConvertedContactId, Guid? ConvertedCompanyId, Guid? ConvertedDealId, uint Version);

public class LeadListQuery : ListQuery
{
    public LeadStatus[]? Status { get; set; }
    public LeadSource? Source { get; set; }
    public Guid? OwnerId { get; set; }
    public bool Unassigned { get; set; }
    public string? Industry { get; set; }
    public int? MinScore { get; set; }
    public int? MaxScore { get; set; }
    public DateTimeOffset? CreatedFrom { get; set; }
    public DateTimeOffset? CreatedTo { get; set; }
}

public interface ILeadFields
{
    string FirstName { get; }
    string LastName { get; }
    string? Email { get; }
    string? Phone { get; }
    string? CompanyName { get; }
    string? JobTitle { get; }
    LeadSource Source { get; }
    string? Industry { get; }
    string? Location { get; }
    int Score { get; }
    string? Description { get; }
}

public record CreateLeadRequest(
    string FirstName, string LastName, string? Email, string? Phone, string? CompanyName, string? JobTitle,
    LeadSource Source, string? Industry, string? Location, int Score, string? Description,
    Guid? OwnerId, bool AllowDuplicate) : ILeadFields;

public record UpdateLeadRequest(
    string FirstName, string LastName, string? Email, string? Phone, string? CompanyName, string? JobTitle,
    LeadSource Source, string? Industry, string? Location, int Score, string? Description, uint Version) : ILeadFields;

public record ChangeLeadStatusRequest(LeadStatus Status, uint Version);

public record BulkUpdateLeadsRequest(IReadOnlyList<Guid> Ids, LeadStatus? Status, Guid? OwnerId, bool Archive);

public record BulkResult(int Updated, int Skipped);

public record ConvertLeadRequest(
    Guid? ExistingContactId, Guid? ExistingCompanyId, bool CreateCompany,
    bool CreateDeal, string? DealName, decimal DealValue, DateOnly? ExpectedCloseDate, uint Version);

public record ConvertLeadResult(Guid ContactId, Guid? CompanyId, Guid? DealId);

public record DuplicateMatch(Guid Id, string Name, string? Email, string? Phone, string MatchedOn);

public record ImportRowError(int Line, string Message);

public record ImportResult(int Imported, int Duplicates, IReadOnlyList<ImportRowError> Errors);

public class LeadFieldsValidator : AbstractValidator<ILeadFields>
{
    public LeadFieldsValidator()
    {
        RuleFor(x => x.FirstName).RequiredText(100);
        RuleFor(x => x.LastName).RequiredText(100);
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Phone).OptionalPhone();
        RuleFor(x => x.CompanyName).OptionalText();
        RuleFor(x => x.JobTitle).OptionalText(150);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Industry).OptionalText(100);
        RuleFor(x => x.Location).OptionalText();
        RuleFor(x => x.Score).InclusiveBetween(0, Lead.MaxScore);
        RuleFor(x => x.Description).OptionalText(4000);
    }
}

public class CreateLeadValidator : AbstractValidator<CreateLeadRequest>
{
    public CreateLeadValidator() => Include(new LeadFieldsValidator());
}

public class UpdateLeadValidator : AbstractValidator<UpdateLeadRequest>
{
    public UpdateLeadValidator() => Include(new LeadFieldsValidator());
}

public class ChangeLeadStatusValidator : AbstractValidator<ChangeLeadStatusRequest>
{
    public ChangeLeadStatusValidator() => RuleFor(x => x.Status).IsInEnum();
}

public class BulkUpdateLeadsValidator : AbstractValidator<BulkUpdateLeadsRequest>
{
    public BulkUpdateLeadsValidator()
    {
        RuleFor(x => x.Ids).NotEmpty().Must(ids => ids is null || ids.Count <= 500)
            .WithMessage("Change up to 500 leads at a time.");
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x).Must(x => x.Status is not null || x.OwnerId is not null || x.Archive)
            .WithName("changes").WithMessage("Choose what to change.");
    }
}

public class ConvertLeadValidator : AbstractValidator<ConvertLeadRequest>
{
    public ConvertLeadValidator()
    {
        RuleFor(x => x.DealName).NotEmpty().When(x => x.CreateDeal).MaximumLength(200);
        RuleFor(x => x.DealValue).InclusiveBetween(0, 1_000_000_000_000m);
    }
}

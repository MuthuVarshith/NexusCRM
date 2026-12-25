using FluentValidation;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Deals;

public record StageDto(Guid Id, string Name, int Position, int Probability, StageKind Kind);

public record DealDto(
    Guid Id, string Name, PersonDto? Company, PersonDto? Contact, decimal Value, string Currency, decimal ExchangeRate,
    decimal BaseValue, int Probability, DateOnly? ExpectedCloseDate, PersonDto? Owner, Guid PipelineId,
    string PipelineName, StageDto Stage, DealStatus Status, DateTimeOffset? ClosedAt, string? LostReason,
    DateTimeOffset StageChangedAt, string? Description, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, uint Version);

public class DealListQuery : ListQuery
{
    public Guid? OwnerId { get; set; }
    public Guid? PipelineId { get; set; }
    public Guid? StageId { get; set; }
    public DealStatus? Status { get; set; }
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
    public DateOnly? CloseFrom { get; set; }
    public DateOnly? CloseTo { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? ContactId { get; set; }
}

public record SaveDealRequest(
    string Name, Guid? CompanyId, Guid? ContactId, decimal Value, string Currency, decimal? ExchangeRate,
    int? Probability, DateOnly? ExpectedCloseDate, Guid? OwnerId, Guid? StageId, string? Description, uint Version);

/// <param name="AfterDealId">The card directly above the drop position, or null for the top of the column.</param>
public record MoveDealRequest(Guid StageId, Guid? AfterDealId, string? LostReason, uint Version);

public record CloseDealRequest(bool Won, string? LostReason, uint Version);

public record StageHistoryDto(
    Guid Id, string? FromStage, string ToStage, string? ChangedBy, DateTimeOffset ChangedAt, decimal BaseValue);

public record BoardCardDto(
    Guid Id, string Name, string? CompanyName, string? ContactName, decimal Value, string Currency, decimal BaseValue,
    int Probability, DateOnly? ExpectedCloseDate, PersonDto? Owner, DateTimeOffset StageChangedAt, uint Version);

public record BoardColumnDto(
    StageDto Stage, int DealCount, decimal TotalValue, decimal WeightedValue, IReadOnlyList<BoardCardDto> Deals);

public record BoardDto(
    Guid PipelineId, string PipelineName, string Currency, decimal OpenValue, decimal WeightedValue,
    IReadOnlyList<BoardColumnDto> Columns);

public class SaveDealValidator : AbstractValidator<SaveDealRequest>
{
    public SaveDealValidator()
    {
        RuleFor(x => x.Name).RequiredText();
        RuleFor(x => x.Value).InclusiveBetween(0, 1_000_000_000_000m);
        RuleFor(x => x.Currency).CurrencyCode();
        RuleFor(x => x.ExchangeRate).ExclusiveBetween(0, 1_000_000m);
        RuleFor(x => x.Probability).InclusiveBetween(0, 100);
        RuleFor(x => x.Description).OptionalText(4000);
    }
}

public class MoveDealValidator : AbstractValidator<MoveDealRequest>
{
    public MoveDealValidator()
    {
        RuleFor(x => x.StageId).NotEmpty();
        RuleFor(x => x.LostReason).OptionalText(500);
    }
}

public class CloseDealValidator : AbstractValidator<CloseDealRequest>
{
    public CloseDealValidator() => RuleFor(x => x.LostReason).OptionalText(500);
}

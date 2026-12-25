using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Domain.Crm;

public enum DealStatus { Open, Won, Lost }

public class Deal : CrmRecord
{
    public required string Name { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }

    public decimal Value { get; private set; }
    public string Currency { get; private set; } = "USD";

    /// <summary>Units of the organization's currency per unit of <see cref="Currency"/>, fixed when the value is set.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    /// <summary><see cref="Value"/> in the organization's currency. Every total and report sums this column.</summary>
    public decimal BaseValue { get; private set; }

    public int Probability { get; set; }
    public DateOnly? ExpectedCloseDate { get; set; }
    public Guid? OwnerId { get; set; }
    public TenantMembership? Owner { get; set; }

    public Guid PipelineId { get; private set; }
    public Pipeline Pipeline { get; private set; } = null!;
    public Guid StageId { get; private set; }
    public PipelineStage Stage { get; private set; } = null!;
    public DealStatus Status { get; private set; } = DealStatus.Open;
    public DateTimeOffset? ClosedAt { get; private set; }
    public string? LostReason { get; private set; }
    public DateTimeOffset StageChangedAt { get; private set; }

    /// <summary>Sort position inside a board column. Fractional, so a drop rewrites one row and not the column.</summary>
    public double BoardPosition { get; set; }

    public string? Description { get; set; }
    public List<DealStageHistory> StageHistory { get; } = [];

    public void SetValue(decimal value, string currency, decimal exchangeRate)
    {
        if (value < 0) throw new DomainException("A deal's value cannot be negative.");
        if (exchangeRate <= 0) throw new DomainException("The exchange rate must be greater than zero.");
        Value = value;
        Currency = currency.ToUpperInvariant();
        ExchangeRate = exchangeRate;
        BaseValue = decimal.Round(value * exchangeRate, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Moves the deal to a stage, keeping status, probability, close date and history consistent.</summary>
    /// <returns>False when the deal is already in that stage.</returns>
    public bool MoveTo(PipelineStage stage, Guid? changedById, DateTimeOffset now, string? lostReason = null)
    {
        if (stage.Id == StageId) return false;

        StageHistory.Add(new DealStageHistory
        {
            DealId = Id,
            FromStageId = StageId == Guid.Empty ? null : StageId,
            ToStageId = stage.Id,
            ChangedById = changedById,
            ChangedAt = now,
            BaseValue = BaseValue
        });

        PipelineId = stage.PipelineId;
        StageId = stage.Id;
        StageChangedAt = now;
        Probability = stage.Probability;
        Status = stage.Kind switch
        {
            StageKind.Won => DealStatus.Won,
            StageKind.Lost => DealStatus.Lost,
            _ => DealStatus.Open
        };
        ClosedAt = Status == DealStatus.Open ? null : now;
        LostReason = Status == DealStatus.Lost ? lostReason : null;
        return true;
    }
}

public class DealStageHistory : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DealId { get; set; }
    public Deal Deal { get; set; } = null!;
    public Guid? FromStageId { get; set; }
    public PipelineStage? FromStage { get; set; }
    public Guid ToStageId { get; set; }
    public PipelineStage ToStage { get; set; } = null!;
    public Guid? ChangedById { get; set; }
    public TenantMembership? ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public decimal BaseValue { get; set; }
}

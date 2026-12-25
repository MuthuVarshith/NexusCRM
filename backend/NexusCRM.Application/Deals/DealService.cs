using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Deals;

public class DealService(
    IAppDbContext db, RecordAccess access, WorkContext work, EventRecorder events, Notifier notifier, TimeProvider clock)
{
    private const int MaxExportRows = 50_000;

    private static readonly SortMap<Deal> Sorts = new("-createdAt")
    {
        ["createdAt"] = d => d.CreatedAt,
        ["updatedAt"] = d => d.UpdatedAt,
        ["name"] = d => d.Name,
        ["value"] = d => d.BaseValue,
        ["probability"] = d => d.Probability,
        ["expectedCloseDate"] = d => d.ExpectedCloseDate,
        ["stage"] = d => d.Stage.Position
    };

    private static readonly Expression<Func<Deal, DealDto>> ToDto = d => new DealDto(
        d.Id, d.Name,
        d.Company == null ? null : new PersonDto(d.Company.Id, d.Company.Name),
        d.Contact == null ? null : new PersonDto(d.Contact.Id, d.Contact.FirstName + " " + d.Contact.LastName),
        d.Value, d.Currency, d.ExchangeRate, d.BaseValue, d.Probability, d.ExpectedCloseDate,
        d.Owner == null ? null : new PersonDto(d.Owner.UserId, d.Owner.User.FirstName + " " + d.Owner.User.LastName),
        d.PipelineId, d.Pipeline.Name,
        new StageDto(d.Stage.Id, d.Stage.Name, d.Stage.Position, d.Stage.Probability, d.Stage.Kind),
        d.Status, d.ClosedAt, d.LostReason, d.StageChangedAt, d.Description, d.CreatedAt, d.UpdatedAt, d.Version);

    public Task<PagedResult<DealDto>> ListAsync(DealListQuery query, CancellationToken ct) =>
        Sorts.Apply(Filter(query), query.Sort).ThenBy(d => d.Id).Select(ToDto).ToPagedAsync(query, ct);

    public async Task<DealDto> GetAsync(Guid id, CancellationToken ct) =>
        await access.Deals().AsNoTracking().Where(d => d.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Deal");

    public async Task<DealDto> CreateAsync(SaveDealRequest request, CancellationToken ct)
    {
        var deal = new Deal { Name = "", BoardPosition = clock.GetUtcNow().ToUnixTimeMilliseconds() };
        await ApplyAsync(deal, request, ct);
        deal.OwnerId = await access.ResolveNewOwnerAsync(request.OwnerId, Permission.AssignDeal, ct);

        var stages = db.PipelineStages.AsQueryable();
        var stage = request.StageId is { } stageId
            ? await stages.FindOrThrowAsync(stageId, "Pipeline stage", ct)
            : await stages.Where(s => s.Pipeline.IsDefault).OrderBy(s => s.Position).FirstAsync(ct);
        deal.MoveTo(stage, work.UserId, clock.GetUtcNow());
        if (request.Probability is { } probability && deal.Status == DealStatus.Open) deal.Probability = probability;

        db.Deals.Add(deal);
        events.Raise(CrmEventType.DealCreated, RecordType.Deal, deal.Id);
        if (deal.Status != DealStatus.Open) RaiseStageEvents(deal);
        NotifyAssigned(deal);
        await db.SaveChangesAsync(ct);
        return await GetAsync(deal.Id, ct);
    }

    /// <summary>Edits the deal's own details. Stage and owner have their own operations.</summary>
    public async Task<DealDto> UpdateAsync(Guid id, SaveDealRequest request, CancellationToken ct)
    {
        var deal = await access.Deals().FindOrThrowAsync(id, "Deal", ct);
        deal.EnsureVersion(request.Version);
        await ApplyAsync(deal, request, ct);
        if (request.Probability is { } probability && deal.Status == DealStatus.Open) deal.Probability = probability;
        notifier.Notify(deal.OwnerId, NotificationType.DealUpdated, $"{deal.Name} was updated", null, RecordType.Deal, id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<DealDto> AssignAsync(Guid id, AssignRequest request, CancellationToken ct)
    {
        var deal = await access.Deals().FindOrThrowAsync(id, "Deal", ct);
        deal.EnsureVersion(request.Version);
        if (request.OwnerId is { } owner) await access.EnsureActiveMemberAsync(owner, ct);
        if (deal.OwnerId != request.OwnerId)
        {
            deal.OwnerId = request.OwnerId;
            NotifyAssigned(deal);
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<DealDto> MoveAsync(Guid id, MoveDealRequest request, CancellationToken ct)
    {
        var deal = await access.Deals().FindOrThrowAsync(id, "Deal", ct);
        deal.EnsureVersion(request.Version);
        var stage = await db.PipelineStages.AsQueryable().FindOrThrowAsync(request.StageId, "Pipeline stage", ct);
        deal.BoardPosition = await PositionAfterAsync(id, stage.Id, request.AfterDealId, ct);
        MoveTo(deal, stage, request.LostReason);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<DealDto> CloseAsync(Guid id, CloseDealRequest request, CancellationToken ct)
    {
        var deal = await access.Deals().FindOrThrowAsync(id, "Deal", ct);
        deal.EnsureVersion(request.Version);
        var kind = request.Won ? StageKind.Won : StageKind.Lost;
        var stage = await db.PipelineStages.FirstAsync(s => s.PipelineId == deal.PipelineId && s.Kind == kind, ct);
        MoveTo(deal, stage, request.LostReason);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken ct)
    {
        var deal = await access.Deals().FindOrThrowAsync(id, "Deal", ct);
        deal.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StageHistoryDto>> StageHistoryAsync(Guid id, CancellationToken ct)
    {
        await access.Deals().AsNoTracking().FindOrThrowAsync(id, "Deal", ct);
        return await db.DealStageHistory.AsNoTracking().Where(h => h.DealId == id)
            .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Select(h => new StageHistoryDto(
                h.Id, h.FromStage == null ? null : h.FromStage.Name, h.ToStage.Name,
                h.ChangedBy == null ? null : h.ChangedBy.User.FirstName + " " + h.ChangedBy.User.LastName,
                h.ChangedAt, h.BaseValue))
            .ToListAsync(ct);
    }

    public async Task<FileContent> ExportAsync(DealListQuery query, CancellationToken ct)
    {
        var deals = await Sorts.Apply(Filter(query), query.Sort).ThenBy(d => d.Id)
            .Take(MaxExportRows).Select(ToDto).ToListAsync(ct);
        return Csv.Write("deals.csv",
            ["Name", "Company", "Contact", "Value", "Currency", "Value (organization currency)", "Probability", "Pipeline",
                "Stage", "Status", "Expected close", "Closed", "Lost reason", "Owner", "Created"],
            deals.Select(d => new object?[]
            {
                d.Name, d.Company?.Name, d.Contact?.Name, d.Value, d.Currency, d.BaseValue, d.Probability, d.PipelineName,
                d.Stage.Name, d.Status.ToString(), d.ExpectedCloseDate, d.ClosedAt, d.LostReason, d.Owner?.Name, d.CreatedAt
            }));
    }

    private IQueryable<Deal> Filter(DealListQuery q) => access.Deals().AsNoTracking()
        .MatchingSearch(q.Search)
        .WhereIf(q.OwnerId is not null, d => d.OwnerId == q.OwnerId)
        .WhereIf(q.PipelineId is not null, d => d.PipelineId == q.PipelineId)
        .WhereIf(q.StageId is not null, d => d.StageId == q.StageId)
        .WhereIf(q.Status is not null, d => d.Status == q.Status)
        .WhereIf(q.MinValue is not null, d => d.BaseValue >= q.MinValue)
        .WhereIf(q.MaxValue is not null, d => d.BaseValue <= q.MaxValue)
        .WhereIf(q.CloseFrom is not null, d => d.ExpectedCloseDate >= q.CloseFrom)
        .WhereIf(q.CloseTo is not null, d => d.ExpectedCloseDate <= q.CloseTo)
        .WhereIf(q.CompanyId is not null, d => d.CompanyId == q.CompanyId)
        .WhereIf(q.ContactId is not null, d => d.ContactId == q.ContactId);

    private async Task ApplyAsync(Deal deal, SaveDealRequest request, CancellationToken ct)
    {
        await access.EnsureCustomerVisibleAsync(
            request.ContactId == deal.ContactId ? null : request.ContactId,
            request.CompanyId == deal.CompanyId ? null : request.CompanyId, ct);

        var baseCurrency = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Currency).FirstAsync(ct);
        var sameCurrency = string.Equals(baseCurrency, request.Currency, StringComparison.OrdinalIgnoreCase);
        if (!sameCurrency && request.ExchangeRate is null)
            throw new DomainException($"Enter the exchange rate from {request.Currency.ToUpperInvariant()} to {baseCurrency}.");

        deal.Name = request.Name.Trim();
        deal.CompanyId = request.CompanyId;
        deal.ContactId = request.ContactId;
        deal.SetValue(request.Value, request.Currency, sameCurrency ? 1m : request.ExchangeRate!.Value);
        deal.ExpectedCloseDate = request.ExpectedCloseDate;
        deal.Description = Text.Clean(request.Description);
    }

    private void MoveTo(Deal deal, PipelineStage stage, string? lostReason)
    {
        if (!deal.MoveTo(stage, work.UserId, clock.GetUtcNow(), Text.Clean(lostReason))) return;
        RaiseStageEvents(deal);
        if (deal.Status == DealStatus.Won)
            notifier.Notify(deal.OwnerId, NotificationType.DealWon, $"{deal.Name} was won", null, RecordType.Deal, deal.Id);
        else
            notifier.Notify(deal.OwnerId, NotificationType.DealUpdated, $"{deal.Name} moved to {stage.Name}", null,
                RecordType.Deal, deal.Id);
    }

    private void RaiseStageEvents(Deal deal)
    {
        events.Raise(CrmEventType.DealStageChanged, RecordType.Deal, deal.Id);
        if (deal.Status == DealStatus.Won) events.Raise(CrmEventType.DealWon, RecordType.Deal, deal.Id);
        if (deal.Status == DealStatus.Lost) events.Raise(CrmEventType.DealLost, RecordType.Deal, deal.Id);
    }

    private void NotifyAssigned(Deal deal) => notifier.Notify(
        deal.OwnerId, NotificationType.DealAssigned, $"{deal.Name} was assigned to you", null, RecordType.Deal, deal.Id);

    /// <summary>Halfway between the card above and the card below, so only the moved deal is written.</summary>
    private async Task<double> PositionAfterAsync(Guid movedId, Guid stageId, Guid? afterDealId, CancellationToken ct)
    {
        var column = access.Deals().Where(d => d.StageId == stageId && d.Id != movedId);
        // The board lists newest first, so "above" means a higher position.
        var above = afterDealId is null
            ? null
            : await column.Where(d => d.Id == afterDealId).Select(d => (double?)d.BoardPosition).FirstOrDefaultAsync(ct);
        var below = await column.Where(d => above == null || d.BoardPosition < above)
            .MaxAsync(d => (double?)d.BoardPosition, ct);

        return (above, below) switch
        {
            (null, null) => clock.GetUtcNow().ToUnixTimeMilliseconds(),
            (null, { } b) => b + 1024,
            ({ } a, null) => a - 1024,
            ({ } a, { } b) => (a + b) / 2
        };
    }
}

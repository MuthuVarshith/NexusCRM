using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Deals;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Pipelines;

public record PipelineDto(Guid Id, string Name, bool IsDefault, IReadOnlyList<StageDto> Stages);

public record StageInput(Guid? Id, string Name, int Probability, StageKind Kind);

public record SavePipelineRequest(string Name, bool IsDefault, IReadOnlyList<StageInput> Stages);

public class SavePipelineValidator : AbstractValidator<SavePipelineRequest>
{
    public SavePipelineValidator()
    {
        RuleFor(x => x.Name).RequiredText(100);
        RuleFor(x => x.Stages).NotEmpty().Must(s => s is null || s.Count <= 15).WithMessage("Use up to 15 stages.");
        RuleForEach(x => x.Stages).ChildRules(stage =>
        {
            stage.RuleFor(s => s.Name).RequiredText(60);
            stage.RuleFor(s => s.Probability).InclusiveBetween(0, 100);
            stage.RuleFor(s => s.Kind).IsInEnum();
        });
    }
}

public class PipelineService(IAppDbContext db, RecordAccess access, WorkContext work, TimeProvider clock)
{
    private const int CardsPerColumn = 100;
    private static readonly TimeSpan ClosedDealsOnBoard = TimeSpan.FromDays(30);

    public async Task<IReadOnlyList<PipelineDto>> ListAsync(CancellationToken ct) =>
        await db.Pipelines.AsNoTracking().OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name)
            .Select(p => new PipelineDto(p.Id, p.Name, p.IsDefault, p.Stages.OrderBy(s => s.Position)
                .Select(s => new StageDto(s.Id, s.Name, s.Position, s.Probability, s.Kind)).ToList()))
            .ToListAsync(ct);

    public async Task<PipelineDto> GetAsync(Guid id, CancellationToken ct) =>
        (await ListAsync(ct)).FirstOrDefault(p => p.Id == id) ?? throw new NotFoundException("Pipeline");

    public async Task<PipelineDto> CreateAsync(SavePipelineRequest request, CancellationToken ct)
    {
        var pipeline = new Pipeline { Name = request.Name.Trim() };
        pipeline.SetStages(request.Stages.Select(NewStage).ToList());
        db.Pipelines.Add(pipeline);
        return await SaveAsync(pipeline, request.IsDefault, ct);
    }

    public async Task<PipelineDto> UpdateAsync(Guid id, SavePipelineRequest request, CancellationToken ct)
    {
        var pipeline = await db.Pipelines.Include(p => p.Stages).FindOrThrowAsync(id, "Pipeline", ct);
        if (pipeline.IsDefault && !request.IsDefault)
            throw new DomainException("Make another pipeline the default first.");

        var stages = new List<PipelineStage>();
        foreach (var input in request.Stages)
        {
            if (input.Id is null)
            {
                stages.Add(NewStage(input));
                continue;
            }
            var stage = pipeline.Stages.FirstOrDefault(s => s.Id == input.Id) ?? throw new NotFoundException("Pipeline stage");
            // Changing what a stage means would silently reopen or close every deal in it.
            if (stage.Kind != input.Kind) throw new DomainException($"The type of the stage \"{stage.Name}\" cannot be changed.");
            stage.Name = input.Name.Trim();
            stage.Probability = input.Probability;
            stages.Add(stage);
        }

        var removed = pipeline.Stages.Where(s => !stages.Contains(s)).ToList();
        foreach (var stage in removed)
            if (await db.DealStageHistory.AnyAsync(h => h.ToStageId == stage.Id || h.FromStageId == stage.Id, ct))
                throw new DomainException($"The stage \"{stage.Name}\" has deal history and cannot be removed. Rename it instead.");

        pipeline.Name = request.Name.Trim();
        pipeline.SetStages(stages);
        db.PipelineStages.RemoveRange(removed);
        return await SaveAsync(pipeline, request.IsDefault, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var pipeline = await db.Pipelines.Include(p => p.Stages).FindOrThrowAsync(id, "Pipeline", ct);
        if (pipeline.IsDefault) throw new DomainException("The default pipeline cannot be deleted.");
        if (await db.Deals.IgnoreQueryFilters([QueryFilters.SoftDelete]).AnyAsync(d => d.PipelineId == id, ct))
            throw new DomainException("This pipeline has deals, including archived ones, and cannot be deleted.");
        db.PipelineStages.RemoveRange(pipeline.Stages);
        db.Pipelines.Remove(pipeline);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The Kanban board. Column totals are computed by the database over every deal; only the first cards of each
    /// column are loaded. Closed columns show recent deals, since they would otherwise grow forever.
    /// </summary>
    public async Task<BoardDto> GetBoardAsync(Guid id, Guid? ownerId, CancellationToken ct)
    {
        var pipeline = await GetAsync(id, ct);
        var currency = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Currency).FirstAsync(ct);
        var closedSince = clock.GetUtcNow() - ClosedDealsOnBoard;

        var deals = access.Deals().AsNoTracking()
            .Where(d => d.PipelineId == id && (d.Status == DealStatus.Open || d.ClosedAt >= closedSince))
            .WhereIf(ownerId is not null, d => d.OwnerId == ownerId);

        var totals = await deals.GroupBy(d => d.StageId)
            .Select(g => new
            {
                StageId = g.Key,
                Count = g.Count(),
                Value = g.Sum(d => d.BaseValue),
                Weighted = g.Sum(d => d.BaseValue * d.Probability / 100m)
            })
            .ToDictionaryAsync(t => t.StageId, ct);

        var cards = (await db.PipelineStages.Where(s => s.PipelineId == id)
                .SelectMany(s => deals.Where(d => d.StageId == s.Id)
                    .OrderByDescending(d => d.BoardPosition).ThenBy(d => d.Id).Take(CardsPerColumn))
                .Select(d => new
                {
                    d.StageId,
                    d.BoardPosition,
                    Card = new BoardCardDto(
                        d.Id, d.Name, d.Company!.Name, d.Contact == null ? null : d.Contact.FirstName + " " + d.Contact.LastName,
                        d.Value, d.Currency, d.BaseValue, d.Probability, d.ExpectedCloseDate,
                        d.Owner == null ? null : new PersonDto(d.Owner.UserId, d.Owner.User.FirstName + " " + d.Owner.User.LastName),
                        d.StageChangedAt, d.Version)
                })
                .ToListAsync(ct))
            .OrderByDescending(c => c.BoardPosition).ThenBy(c => c.Card.Id)
            .ToLookup(c => c.StageId, c => c.Card);

        var columns = pipeline.Stages.Select(s =>
        {
            var total = totals.GetValueOrDefault(s.Id);
            return new BoardColumnDto(s, total?.Count ?? 0, total?.Value ?? 0, total?.Weighted ?? 0, cards[s.Id].ToList());
        }).ToList();
        var open = columns.Where(c => c.Stage.Kind == StageKind.Open).ToList();
        return new BoardDto(id, pipeline.Name, currency, open.Sum(c => c.TotalValue), open.Sum(c => c.WeightedValue), columns);
    }

    private static PipelineStage NewStage(StageInput input) =>
        new() { Name = input.Name.Trim(), Probability = input.Probability, Kind = input.Kind };

    private async Task<PipelineDto> SaveAsync(Pipeline pipeline, bool makeDefault, CancellationToken ct)
    {
        // Two saves in one transaction: a unique index allows only one default at any moment.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (makeDefault && !pipeline.IsDefault)
        {
            await db.Pipelines.Where(p => p.IsDefault).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), ct);
            pipeline.IsDefault = true;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(pipeline.Id, ct);
    }
}

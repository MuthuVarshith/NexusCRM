using NexusCRM.Domain.Common;

namespace NexusCRM.Domain.Crm;

public enum StageKind { Open, Won, Lost }

public class Pipeline : TenantEntity, IAudited
{
    public required string Name { get; set; }
    public bool IsDefault { get; set; }
    public List<PipelineStage> Stages { get; } = [];

    /// <summary>The pipeline every new organization starts with.</summary>
    public static Pipeline CreateDefault()
    {
        var pipeline = new Pipeline { Name = "Sales pipeline", IsDefault = true };
        pipeline.SetStages(
        [
            new() { Name = "Qualification", Probability = 10 },
            new() { Name = "Discovery", Probability = 25 },
            new() { Name = "Proposal", Probability = 50 },
            new() { Name = "Negotiation", Probability = 75 },
            new() { Name = "Closed won", Probability = 100, Kind = StageKind.Won },
            new() { Name = "Closed lost", Probability = 0, Kind = StageKind.Lost }
        ]);
        return pipeline;
    }

    /// <summary>
    /// Replaces the stage list, in order. Deals rely on there being somewhere to start and exactly one way to win
    /// and one way to lose, so those rules are enforced here.
    /// </summary>
    public void SetStages(IReadOnlyList<PipelineStage> stages)
    {
        if (stages.Count(s => s.Kind == StageKind.Open) == 0)
            throw new DomainException("A pipeline needs at least one open stage.");
        if (stages.Count(s => s.Kind == StageKind.Won) != 1 || stages.Count(s => s.Kind == StageKind.Lost) != 1)
            throw new DomainException("A pipeline needs exactly one won stage and one lost stage.");
        if (stages.Select(s => s.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != stages.Count)
            throw new DomainException("Stage names must be different from each other.");

        // Closed stages always sit at the end of the board.
        var ordered = stages.OrderBy(s => s.Kind).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Position = i;
            ordered[i].Probability = ordered[i].Kind switch
            {
                StageKind.Won => 100,
                StageKind.Lost => 0,
                _ => Math.Clamp(ordered[i].Probability, 0, 100)
            };
        }

        Stages.RemoveAll(existing => !ordered.Contains(existing));
        Stages.AddRange(ordered.Where(s => !Stages.Contains(s)));
    }
}

public class PipelineStage : TenantEntity
{
    public Guid PipelineId { get; set; }
    public Pipeline Pipeline { get; set; } = null!;
    public required string Name { get; set; }
    public int Position { get; set; }
    public int Probability { get; set; }
    public StageKind Kind { get; set; } = StageKind.Open;
}

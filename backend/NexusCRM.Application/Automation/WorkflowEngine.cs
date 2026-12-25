using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;

namespace NexusCRM.Application.Automation;

/// <summary>
/// Runs workflows in two steps. An event first becomes one stored execution per matching workflow; a unique index on
/// (workflow, event) makes that step repeatable. Each execution then runs in its own transaction together with
/// everything it changes, so a crash or a retry can never apply it twice.
/// </summary>
public class WorkflowEngine(
    IAppDbContext db, WorkContext work, IEnumerable<IWorkflowActionHandler> handlers, TimeProvider clock)
{
    public const int MaxAttempts = 5;

    public async Task<IReadOnlyList<Guid>> QueueAsync(OutboxEvent trigger, CancellationToken ct)
    {
        if (trigger.Depth >= OutboxEvent.MaxDepth) return [];

        var workflowIds = await db.Workflows
            .Where(w => w.IsActive && w.Trigger == trigger.Type
                && !db.WorkflowExecutions.Any(e => e.WorkflowId == w.Id && e.EventId == trigger.Id))
            .Select(w => w.Id).ToListAsync(ct);
        if (workflowIds.Count > 0)
        {
            var now = clock.GetUtcNow();
            db.WorkflowExecutions.AddRange(workflowIds.Select(id => new WorkflowExecution
            {
                WorkflowId = id,
                EventId = trigger.Id,
                RecordType = trigger.RecordType,
                RecordId = trigger.RecordId,
                EventDepth = trigger.Depth,
                Status = WorkflowExecutionStatus.Pending,
                CreatedAt = now,
                NextAttemptAt = now
            }));
            await db.SaveChangesAsync(ct);
        }
        return await db.WorkflowExecutions
            .Where(e => e.EventId == trigger.Id && e.Status == WorkflowExecutionStatus.Pending)
            .OrderBy(e => e.CreatedAt).Select(e => e.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> DueExecutionsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.WorkflowExecutions
            .Where(e => e.Status == WorkflowExecutionStatus.Pending && e.NextAttemptAt <= now)
            .OrderBy(e => e.NextAttemptAt).Select(e => e.Id).Take(50).ToListAsync(ct);
    }

    public async Task RunAsync(Guid executionId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // SKIP LOCKED: another instance holding this row is already running it.
        var execution = await db.WorkflowExecutions
            .FromSql($"SELECT * FROM workflow_executions WHERE id = {executionId} AND status = 'Pending' FOR UPDATE SKIP LOCKED")
            .SingleOrDefaultAsync(ct);
        if (execution is null) return;

        var workflow = await db.Workflows.AsNoTracking().FirstOrDefaultAsync(w => w.Id == execution.WorkflowId, ct);
        var subject = await WorkflowFields.LoadAsync(db, execution.RecordType, execution.RecordId, ct);
        execution.Attempts++;
        execution.RecordName = subject?.Name ?? "";

        if (workflow is null or { IsActive: false }) Finish(WorkflowExecutionStatus.Skipped, "The workflow was switched off.");
        else if (subject is null) Finish(WorkflowExecutionStatus.Skipped, "The record no longer exists.");
        else if (!ConditionEvaluator.Matches(subject, workflow.Conditions)) Finish(WorkflowExecutionStatus.Skipped, "The conditions were not met.");
        else
        {
            work.EventDepth = execution.EventDepth + 1;
            var steps = new List<string>();
            foreach (var action in workflow.Actions)
            {
                var handler = handlers.First(h => h.Type == action.Type);
                (var summary, subject) = await handler.ExecuteAsync(action, subject, ct);
                steps.Add(summary);
            }
            Finish(WorkflowExecutionStatus.Succeeded, string.Join(" ", steps));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        void Finish(WorkflowExecutionStatus status, string summary)
        {
            execution.Status = status;
            execution.Summary = summary;
            execution.CompletedAt = clock.GetUtcNow();
            execution.NextAttemptAt = null;
        }
    }

    /// <summary>Records a failed run in a fresh scope, after the run's own transaction was rolled back.</summary>
    public async Task RecordFailureAsync(Guid executionId, CancellationToken ct)
    {
        var execution = await db.WorkflowExecutions.FirstAsync(e => e.Id == executionId, ct);
        execution.Attempts++;
        var now = clock.GetUtcNow();
        if (execution.Attempts >= MaxAttempts)
        {
            execution.Status = WorkflowExecutionStatus.Failed;
            execution.Summary = $"Stopped after {MaxAttempts} failed attempts.";
            execution.CompletedAt = now;
            execution.NextAttemptAt = null;
        }
        else
        {
            execution.Summary = "The last attempt failed and will be retried.";
            execution.NextAttemptAt = now + Backoff.After(execution.Attempts);
        }
        await db.SaveChangesAsync(ct);
    }
}

public static class Backoff
{
    /// <summary>30 seconds, then doubling, up to one hour.</summary>
    public static TimeSpan After(int attempts) =>
        TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, Math.Max(0, attempts - 1))));
}

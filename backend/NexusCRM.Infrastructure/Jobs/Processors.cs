using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Automation;
using NexusCRM.Infrastructure.Persistence;

namespace NexusCRM.Infrastructure.Jobs;

/// <summary>
/// Hands saved business events to the workflow engine. Rows are claimed with SKIP LOCKED, so any number of servers
/// can run this at once. An event may be handled again after a crash; the engine makes that harmless.
/// </summary>
public class OutboxProcessor(
    IServiceScopeFactory scopes, ITenantScopeRunner tenants, TimeProvider clock, ILogger<OutboxProcessor> logger)
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 10;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var now = clock.GetUtcNow();
        var events = await db.OutboxEvents.FromSql($"""
            SELECT * FROM outbox_events WHERE processed_at IS NULL AND next_attempt_at <= {now}
            ORDER BY created_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

        foreach (var e in events)
        {
            try
            {
                var executions = await tenants.RunAsync(e.TenantId, null,
                    services => services.GetRequiredService<WorkflowEngine>().QueueAsync(e, ct));
                foreach (var execution in executions) await RunExecutionAsync(e.TenantId, execution, ct);
                e.ProcessedAt = clock.GetUtcNow();
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Event {EventId} ({EventType}) could not be handled", e.Id, e.Type);
                e.Attempts++;
                e.LastError = exception.GetType().Name;
                e.NextAttemptAt = clock.GetUtcNow() + Backoff.After(e.Attempts);
                if (e.Attempts >= MaxAttempts) e.ProcessedAt = clock.GetUtcNow();
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return events.Count;
    }

    /// <summary>Runs again the workflow executions whose earlier attempt failed.</summary>
    public async Task RetryExecutionsAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var tenantId in await db.Tenants.Select(t => t.Id).ToListAsync(ct))
        {
            var due = await tenants.RunAsync(tenantId, null,
                services => services.GetRequiredService<WorkflowEngine>().DueExecutionsAsync(ct));
            foreach (var execution in due) await RunExecutionAsync(tenantId, execution, ct);
        }
    }

    private async Task RunExecutionAsync(Guid tenantId, Guid executionId, CancellationToken ct)
    {
        try
        {
            await tenants.RunAsync(tenantId, null, async services =>
            {
                await services.GetRequiredService<WorkflowEngine>().RunAsync(executionId, ct);
                return true;
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Workflow execution {ExecutionId} failed", executionId);
            await tenants.RunAsync(tenantId, null, async services =>
            {
                await services.GetRequiredService<WorkflowEngine>().RecordFailureAsync(executionId, ct);
                return true;
            });
        }
    }
}

public class EmailProcessor(IServiceScopeFactory scopes, IEmailSender sender, TimeProvider clock, ILogger<EmailProcessor> logger)
{
    private const int BatchSize = 10;
    private const int MaxAttempts = 8;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var now = clock.GetUtcNow();
        var emails = await db.EmailMessages.FromSql($"""
            SELECT * FROM email_messages WHERE sent_at IS NULL AND attempts < {MaxAttempts} AND next_attempt_at <= {now}
            ORDER BY created_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

        foreach (var email in emails)
        {
            try
            {
                await sender.SendAsync(email.To, email.Subject, email.HtmlBody ?? "", ct);
                email.SentAt = clock.GetUtcNow();
                email.HtmlBody = null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Email {EmailId} could not be sent", email.Id);
                email.Attempts++;
                email.LastError = exception.GetType().Name;
                email.NextAttemptAt = clock.GetUtcNow() + Backoff.After(email.Attempts);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return emails.Count;
    }
}

/// <summary>Visits every organization in its own scope, so the query filters and database policies stay in force.</summary>
public class TaskAlertProcessor(IServiceScopeFactory scopes, ITenantScopeRunner tenants, ILogger<TaskAlertProcessor> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var tenantId in await db.Tenants.Select(t => t.Id).ToListAsync(ct))
        {
            try
            {
                await tenants.RunAsync(tenantId, null, services => services.GetRequiredService<TaskAlertService>().RunAsync(ct));
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogDebug("Another server handled the task alerts of {TenantId}", tenantId);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Task alerts failed for {TenantId}", tenantId);
            }
        }
    }
}

public class CleanupProcessor(IServiceScopeFactory scopes, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow();
        var (week, month) = (now.AddDays(-7), now.AddDays(-30));
        await db.Sessions.Where(s => s.ExpiresAt < week || s.RevokedAt < week).ExecuteDeleteAsync(ct);
        await db.OutboxEvents.Where(e => e.ProcessedAt < week).ExecuteDeleteAsync(ct);
        await db.EmailMessages.Where(e => e.CreatedAt < month).ExecuteDeleteAsync(ct);
    }
}

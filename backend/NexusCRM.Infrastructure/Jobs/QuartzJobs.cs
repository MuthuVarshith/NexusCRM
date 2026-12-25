using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace NexusCRM.Infrastructure.Jobs;

[DisallowConcurrentExecution]
public class OutboxJob(OutboxProcessor outbox) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        while (await outbox.RunAsync(cancellationToken) > 0) { }
    }
}

[DisallowConcurrentExecution]
public class EmailJob(EmailProcessor emails) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken) => await emails.RunAsync(cancellationToken);
}

[DisallowConcurrentExecution]
public class PeriodicJob(TaskAlertProcessor alerts, OutboxProcessor outbox) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        await alerts.RunAsync(cancellationToken);
        await outbox.RetryExecutionsAsync(cancellationToken);
    }
}

[DisallowConcurrentExecution]
public class CleanupJob(CleanupProcessor cleanup) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken) => await cleanup.RunAsync(cancellationToken);
}

public static class JobSetup
{
    /// <summary>
    /// Quartz only decides when to look for work. The work itself lives in PostgreSQL and is claimed there, so the
    /// schedule can stay in memory and every server can run it.
    /// </summary>
    public static IServiceCollection AddScheduledJobs(this IServiceCollection services)
    {
        services.AddQuartz(quartz =>
        {
            Every<OutboxJob>(quartz, TimeSpan.FromSeconds(2));
            Every<EmailJob>(quartz, TimeSpan.FromSeconds(5));
            Every<PeriodicJob>(quartz, TimeSpan.FromSeconds(30));
            Every<CleanupJob>(quartz, TimeSpan.FromHours(6));
        });
        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
        return services;

        static void Every<T>(IQuartzBuilder quartz, TimeSpan interval) where T : class, IJob =>
            quartz.ScheduleJob<T>(trigger => trigger
                .WithSimpleSchedule(s => s.WithInterval(interval).RepeatForever()));
    }
}

using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using NexusCRM.Application.Common;

namespace NexusCRM.Application.Reports;

/// <summary>
/// Keeps expensive summaries for a few seconds, so many open dashboards cost one set of queries. The key always
/// contains the organization, user and role: results depend on all three and must never be shared across them.
/// </summary>
public class SummaryCache(IDistributedCache cache, WorkContext work, ILogger<SummaryCache> logger)
{
    private static readonly DistributedCacheEntryOptions Lifetime = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30) };

    public async Task<T> GetOrCreateAsync<T>(string name, bool refresh, Func<Task<T>> create, CancellationToken ct) where T : class
    {
        var permissions = string.Join(',', work.Permissions.Order().Select(p => (int)p));
        var key = $"summary:{work.RequiredTenantId}:{work.RequiredUserId}:{permissions}:{name}";
        try
        {
            if (!refresh && await cache.GetAsync(key, ct) is { } cached) return JsonSerializer.Deserialize<T>(cached)!;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The cache only saves work. Without it the numbers are still correct, just computed again.
            logger.LogWarning(e, "The summary cache could not be read");
        }

        var value = await create();
        try
        {
            await cache.SetAsync(key, JsonSerializer.SerializeToUtf8Bytes(value), Lifetime, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "The summary cache could not be written");
        }
        return value;
    }
}

using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Common;

namespace NexusCRM.Infrastructure.Persistence;

public class TenantScopeRunner(IServiceScopeFactory scopes) : ITenantScopeRunner
{
    public async Task<T> RunAsync<T>(Guid tenantId, Guid? userId, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<WorkContext>();
        context.SetTenant(tenantId);
        if (userId is { } id) context.SetUser(id, null);
        return await work(scope.ServiceProvider);
    }
}

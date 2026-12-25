using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexusCRM.Application.Common;

namespace NexusCRM.Infrastructure.Persistence;

public static class PersistenceSetup
{
    public static void Configure(DbContextOptionsBuilder options, string connectionString) => options
        .UseNpgsql(connectionString, npgsql => npgsql
            .SetPostgresVersion(19, 0)
            .UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)
            .MigrationsHistoryTable("__EFMigrationsHistory"))
        .UseSnakeCaseNamingConvention()
        // Archived contacts hide their tag links, which is what we want.
        .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
}

/// <summary>Lets <c>dotnet ef</c> build the model without starting the application or reaching a database.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        PersistenceSetup.Configure(options, "Host=localhost;Database=design_time");
        return new AppDbContext(options.Options, new WorkContext());
    }
}

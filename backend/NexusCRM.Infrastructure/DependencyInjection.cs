using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Identity;
using NexusCRM.Infrastructure.Email;
using NexusCRM.Infrastructure.Jobs;
using NexusCRM.Infrastructure.Persistence;
using NexusCRM.Infrastructure.Persistence.Interceptors;
using NexusCRM.Infrastructure.Seeding;
using StackExchange.Redis;

namespace NexusCRM.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddSingleton(TimeProvider.System);
        services.Configure<AppOptions>(configuration.GetSection("App"));

        AddPersistence(services, configuration);
        AddIdentity(services);
        AddRedis(services, configuration);
        AddEmail(services, configuration, environment);

        services.AddSingleton<OutboxProcessor>();
        services.AddSingleton<EmailProcessor>();
        services.AddSingleton<TaskAlertProcessor>();
        services.AddSingleton<CleanupProcessor>();
        if (configuration.GetValue("Jobs:Enabled", true)) services.AddScheduledJobs();
        services.AddScoped<DemoDataSeeder>();
        return services;
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<TenantWriteGuard>();
        services.AddScoped<AuditInterceptor>();
        services.AddScoped<NotificationInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            PersistenceSetup.Configure(options, configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException("ConnectionStrings:Database is not configured."));
            // The guard runs last, so it also checks the audit records added by the interceptor before it.
            options.AddInterceptors(
                provider.GetRequiredService<TenantConnectionInterceptor>(),
                provider.GetRequiredService<AuditInterceptor>(),
                provider.GetRequiredService<NotificationInterceptor>(),
                provider.GetRequiredService<TenantWriteGuard>());
        });
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddSingleton<ITenantScopeRunner, TenantScopeRunner>();
        services.AddSingleton<DatabaseMigrator>();
        // Shared by every server, so cookies issued by one are accepted by the others and survive a restart.
        services.AddDataProtection().SetApplicationName("NexusCRM").PersistKeysToDbContext<AppDbContext>();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // Length beats composition rules, which mostly produce predictable passwords (NIST SP 800-63B).
                options.Password.RequiredLength = 10;
                options.Password.RequiredUniqueChars = 5;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
    }

    private static void AddRedis(IServiceCollection services, IConfiguration configuration)
    {
        var signalR = services.AddSignalR();
        var connection = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(connection))
        {
            // Fine for one server. Several servers need Redis, or live notifications only reach some browsers.
            services.AddDistributedMemoryCache();
            return;
        }

        var options = ConfigurationOptions.Parse(connection);
        options.AbortOnConnectFail = false;
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        services.AddStackExchangeRedisCache(_ => { });
        services.AddOptions<Microsoft.Extensions.Caching.StackExchangeRedis.RedisCacheOptions>()
            .Configure<IConnectionMultiplexer>((cache, redis) =>
            {
                cache.InstanceName = "nexuscrm:";
                cache.ConnectionMultiplexerFactory = () => Task.FromResult(redis);
            });
        signalR.AddStackExchangeRedis(redis =>
        {
            redis.Configuration = options.Clone();
            redis.Configuration.ChannelPrefix = RedisChannel.Literal("nexuscrm");
        });
        services.AddHealthChecks().AddCheck<RedisHealthCheck>("redis", HealthStatus.Degraded, ["ready"]);
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        if (!string.IsNullOrWhiteSpace(configuration["Email:Host"]))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else if (!environment.IsProduction())
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        else if (configuration.GetValue<bool>("HostedDemo:Enabled"))
            services.AddSingleton<IEmailSender, DiscardingEmailSender>();
        else
            throw new InvalidOperationException("Email:Host is required in production.");
    }
}

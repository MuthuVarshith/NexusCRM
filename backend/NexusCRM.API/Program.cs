using NexusCRM.API.Hubs;
using NexusCRM.API.Middleware;
using NexusCRM.API.Setup;
using NexusCRM.Application;
using NexusCRM.Infrastructure;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddHostedDemo();
builder.AddObservability();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddApi();
builder.Services.AddApiSecurity(builder.Configuration);

var app = builder.Build();

if (args is [var command, ..] && await app.TryRunCommandAsync(command)) return;

if (app.Configuration.GetValue<bool>("Security:TrustForwardedHeaders")) app.UseForwardedHeaders();
app.UseHostedDemoScheme();
app.UseSerilogRequestLogging();
app.UseSecurityHeaders();
app.UseWebAppFiles();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseMiddleware<SessionMiddleware>();
app.UseMiddleware<RequestForgeryMiddleware>();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapControllers();
app.MapHub<NotificationHub>(NotificationHub.Path);
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}
app.MapWebApp();

await app.PrepareHostedDemoAsync();
app.Run();

/// <summary>Visible to the integration tests.</summary>
public partial class Program;

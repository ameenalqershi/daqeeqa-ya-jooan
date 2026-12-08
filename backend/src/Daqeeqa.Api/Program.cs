using Daqeeqa.Api.Contracts.V1;
using Daqeeqa.Infrastructure;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
var migrate = args.Contains("--migrate", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--migrate").ToArray());
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    problem.Extensions.TryAdd("code", $"http_{problem.Status ?? 500}");
    problem.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
    problem.Extensions.TryAdd("errors", new Dictionary<string, string[]>());
});
builder.Services.AddHealthChecks().AddCheck<DatabaseReadiness>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(8));
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
var app = builder.Build();
if (migrate)
{
    await using (var scope = app.Services.CreateAsyncScope())
        await scope.ServiceProvider.GetRequiredService<DaqeeqaDbContext>().Database.MigrateAsync();
    await app.DisposeAsync();
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("ready") });
app.MapGet("/api/v1/system/info", () => new SystemInfo("daqeeqa", "v1")).WithName("getSystemInfo");
app.MapGet("/openapi/v1.json", () => Results.Stream(
    typeof(SystemInfo).Assembly.GetManifestResourceStream("Daqeeqa.OpenApi.V1")!, "application/json"));
await app.RunAsync();
public partial class Program { }

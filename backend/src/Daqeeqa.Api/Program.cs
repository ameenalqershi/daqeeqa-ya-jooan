using Daqeeqa.Api.Catalog;
using Microsoft.AspNetCore.Authentication;
using Daqeeqa.Api.Identity;
using System.Threading.RateLimiting;
using Daqeeqa.Api.Contracts.V1;
using Daqeeqa.Infrastructure;
using Daqeeqa.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
var migrate = args.Contains("--migrate", StringComparer.Ordinal);
var bootstrap = args.Contains("--bootstrap-admin",StringComparer.Ordinal);
if(bootstrap&&migrate)throw new InvalidOperationException("Use one operational command at a time.");
var builder = WebApplication.CreateBuilder(args.Where(a => a is not ("--migrate" or "--bootstrap-admin")).ToArray());
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    problem.Extensions.TryAdd("code", $"http_{problem.Status ?? 500}");
    problem.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
    problem.Extensions.TryAdd("errors", new Dictionary<string, string[]>());
});
var authentication = builder.Services.AddAuthentication();
foreach (var audience in new[] { "customer", "courier", "admin" })
    authentication.AddScheme<AuthenticationSchemeOptions, AudienceAuthenticationHandler>(audience,_ => { });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("own-profile",policy => policy.AddAuthenticationSchemes("customer","courier","admin").RequireAuthenticatedUser());
    foreach (var audience in new[] { "customer", "courier", "admin" })
        options.AddPolicy(audience,policy => policy.AddAuthenticationSchemes(audience)
            .RequireAuthenticatedUser().RequireRole(audience));
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("authentication", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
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
if(bootstrap)
{
    await using(var scope=app.Services.CreateAsyncScope())
    {
        var services=scope.ServiceProvider;
        var service=new Daqeeqa.Infrastructure.Identity.InitialAdministratorProvisioner(
            services.GetRequiredService<DaqeeqaDbContext>(),services.GetRequiredService<Daqeeqa.Application.Time.IClock>(),builder.Configuration);
        if(!await service.RunAsync(CancellationToken.None))
            Environment.ExitCode=1;
    }
    await app.DisposeAsync();
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (ctx,next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api/v1/auth") || ctx.Request.Path.StartsWithSegments("/api/v1/me") || ctx.Request.Path.StartsWithSegments("/api/v1/admin"))
    {
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers.Pragma = "no-cache";
        var size = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (size is { IsReadOnly: false }) size.MaxRequestBodySize = 8192;
    }
    await next();
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthentication();
app.MapProfiles();
app.MapUserPreferences();
app.MapAccountAdministration();
app.MapStaffProvisioning();
app.MapCourierOnboarding();
app.MapCustomerCatalog();
app.MapAdminCatalog();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("ready") });
app.MapGet("/api/v1/system/info", () => new SystemInfo("daqeeqa", "v1")).WithName("getSystemInfo");
app.MapGet("/openapi/v1.json", () => Results.Stream(
    typeof(SystemInfo).Assembly.GetManifestResourceStream("Daqeeqa.OpenApi.V1")!, "application/json"));
await app.RunAsync();
public partial class Program { }

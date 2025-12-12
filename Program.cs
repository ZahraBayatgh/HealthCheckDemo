using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// ----------------------
// Services
// ----------------------
builder.Services.AddControllers();

// ----------------------
// HealthChecks
// ----------------------
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "basic" })
    
    .AddSqlServer(
        connectionString: builder.Configuration.GetConnectionString("SqlServer")!,
        name: "sqlserver",
        failureStatus: HealthStatus.Degraded,
        tags: new[] { "database", "sql" })

    .AddRedis(
        redisConnectionString: builder.Configuration.GetConnectionString("Redis")!,
        name: "redis",
        tags: new[] { "cache", "redis" })

    .AddUrlGroup(
        uri: new Uri("https://www.google.com"),
        name: "google-check",
        tags: new[] { "external" })
   
    .AddUrlGroup(
         uri: new Uri(builder.Configuration["HealthCheckUrls:GetStockIns1"]!), 
         name: "GetStockIns1-5sec", 
         httpMethod: HttpMethod.Get,
         timeout: TimeSpan.FromSeconds(3), 
         tags: new[] { "external", "slowIns1" })
    .AddUrlGroup(
         uri: new Uri(builder.Configuration["HealthCheckUrls:GetStockIns2"]!),
         name: "GetStockIns2-5sec",
         httpMethod: HttpMethod.Get,
         timeout: TimeSpan.FromSeconds(3),
         tags: new[] { "external", "slowIns2" })

    .AddCheck<MemoryHealthCheck>("memory_check", tags: new[] { "system" });


// ----------------------
// HealthChecks UI
// ----------------------
builder.Services.AddHealthChecksUI(setup =>
{
    setup.SetEvaluationTimeInSeconds(10); 
    setup.MaximumHistoryEntriesPerEndpoint(50);
    setup.AddHealthCheckEndpoint("all-checks", "/hc");      
    setup.AddHealthCheckEndpoint("databases", "/health-ready");      
})
.AddInMemoryStorage(); // .AddSqlServerStorage

var app = builder.Build();

// ----------------------
// Middleware
// ----------------------
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// ----------------------
// HealthCheck Endpoints
// ----------------------
app.MapHealthChecks("/hc", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health-ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("database") || r.Tags.Contains("cache"),
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health-live", new HealthCheckOptions
{
    Predicate = _ => false 
});

// UI
app.MapHealthChecksUI(setup => setup.UIPath = "/health-ui");

// Redirect 
app.MapGet("/", () => Results.Redirect("/health-ui"));

// ----------------------
// Run
// ----------------------
app.Run();

// ----------------------
// Custom Memory HealthCheck
// ----------------------
public class MemoryHealthCheck : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var allocated = GC.GetTotalMemory(forceFullCollection: false);
        var data = new Dictionary<string, object>
        {
            { "AllocatedBytes", allocated },
            { "Gen0Collections", GC.CollectionCount(0) }
        };

        var status = allocated > 1_000_000_000 ? HealthStatus.Degraded : HealthStatus.Healthy;

        return Task.FromResult(new HealthCheckResult(
            status: status,
            description: status == HealthStatus.Degraded
                ? "High memory usage detected!"
                : "Memory usage is normal.",
            data: data));
    }
}

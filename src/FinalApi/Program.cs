using FinalApi.Data;
using FinalApi.Health;
using FinalApi.Models;
using FinalApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// --- Data: EF Core InMemory, registered normally (no startup dependency calls). ---
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("FinalApiDb"));

// --- Health checks: liveness and readiness are separate, by tag. ---
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("Process is alive."), tags: new[] { "live" })
    .AddCheck<DependencyReadinessHealthCheck>("dependency", tags: new[] { "ready" });

// --- Background work that honors cancellation. ---
builder.Services.AddHostedService<OrderWorker>();

// --- Graceful shutdown window. ---
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(30);
});

var app = builder.Build();

// Lightweight seeding — fast startup means fast recovery.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Orders.Any())
    {
        db.Orders.AddRange(
            new Order { Id = 1, Number = "ORD-1001", Total = 49.90m, Status = "Paid" },
            new Order { Id = 2, Number = "ORD-1002", Total = 12.00m, Status = "Pending" },
            new Order { Id = 3, Number = "ORD-1003", Total = 230.50m, Status = "Shipped" });
        db.SaveChanges();
    }
}

app.Logger.LogInformation("Quick Recovery demo started.");

app.MapGet("/", () => "FinalApi — the complete Quick Recovery version.");

app.MapGet("/orders/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
{
    var order = await db.Orders.FindAsync(new object?[] { id }, ct);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

// Liveness: process-only. Never fails on a dependency outage (avoids restart storms).
app.MapHealthChecks("/health/live", new()
{
    Predicate = check => check.Tags.Contains("live")
});

// Readiness: fails when a required dependency is down, so traffic is routed elsewhere
// while this instance stays up and recovers.
app.MapHealthChecks("/health/ready", new()
{
    Predicate = check => check.Tags.Contains("ready")
});

app.Run();

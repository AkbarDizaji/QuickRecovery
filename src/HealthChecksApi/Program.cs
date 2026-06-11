using HealthChecksApi.Data;
using HealthChecksApi.Health;
using HealthChecksApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("HealthChecksApiDb"));


builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("Process is alive."), tags: new[] { "live" })
    .AddCheck<DependencyReadinessHealthCheck>("dependency", tags: new[] { "ready" });

var app = builder.Build();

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

app.MapGet("/", () => "HealthChecksApi — correct liveness vs readiness probes.");

app.MapGet("/orders/{id:int}", async (int id, AppDbContext db) =>
{
    var order = await db.Orders.FindAsync(id);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

app.MapHealthChecks("/health/live", new()
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new()
{
    Predicate = check => check.Tags.Contains("ready")
});

app.Run();

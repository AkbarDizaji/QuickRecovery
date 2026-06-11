using BadApi.Data;
using BadApi.Models;
using BadApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("BadApiDb"));

builder.Services.AddHostedService<OrderWorker>();

var app = builder.Build();

// Seed a few demo orders.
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

var startupDelaySeconds = builder.Configuration.GetValue("Demo:SimulatedStartupDelaySeconds", 5);
app.Logger.LogInformation("Simulating heavy startup work for {Seconds}s (this slows recovery)...", startupDelaySeconds);
await Task.Delay(TimeSpan.FromSeconds(startupDelaySeconds));

app.Logger.LogInformation("Checking dependency during startup (blocks readiness)...");
await Task.Delay(TimeSpan.FromSeconds(1)); // pretend we ping a downstream dependency
app.Logger.LogInformation("Startup dependency check complete.");

app.MapGet("/", () => "BadApi — problematic baseline for the Quick Recovery demo.");

app.MapGet("/orders/{id:int}", async (int id, AppDbContext db) =>
{
    var order = await db.Orders.FindAsync(id);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

app.MapGet("/health", (IConfiguration config) =>
{
    var simulateFailure = config.GetValue<bool>("Demo:SimulateDependencyFailure");

    // Pretend to check the database/dependency synchronously inside the probe.
    if (simulateFailure)
    {
        return Results.Json(new { status = "Unhealthy", reason = "dependency unavailable" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    return Results.Json(new { status = "Healthy" });
});

app.Run();

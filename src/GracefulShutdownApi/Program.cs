using GracefulShutdownApi.Data;
using GracefulShutdownApi.Models;
using GracefulShutdownApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("GracefulShutdownApiDb"));

builder.Services.AddHostedService<OrderWorker>();

// Give the host up to 30s to finish/cancel in-flight work before it is force-stopped.
// A sane shutdown timeout lets graceful shutdown actually complete; too short and the
// host kills work mid-flight, too long and a stuck worker stalls every deploy.
builder.Services.Configure<HostOptions>(options =>
{
    options.ShutdownTimeout = TimeSpan.FromSeconds(30);
});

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

// Surface the host's shutdown sequence in the logs so the graceful exit is
// obvious on camera: "stopping" fires the moment Ctrl+C is pressed, "stopped"
// fires once every hosted service (incl. OrderWorker) has cleanly wound down.
var lifetime = app.Lifetime;
lifetime.ApplicationStopping.Register(() =>
    app.Logger.LogInformation("Application is stopping — signalling hosted services to cancel..."));
lifetime.ApplicationStopped.Register(() =>
    app.Logger.LogInformation("Application stopped cleanly. Recovery is fast because shutdown is fast."));

app.MapGet("/", () => "GracefulShutdownApi — clean shutdown is part of recovery.");

// Endpoints accept a CancellationToken (bound to the request) and pass it to EF Core,
// so an aborted/timed-out request doesn't keep doing work no one is waiting for.
app.MapGet("/orders/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
{
    var order = await db.Orders.FindAsync(new object?[] { id }, ct);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

app.Run();

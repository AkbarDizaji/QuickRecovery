using FastStartupApi.Data;
using FastStartupApi.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("FastStartupApiDb"));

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

// A small, themed startup message (the only place the Dunkirk metaphor appears in code).
app.Logger.LogInformation("Quick Recovery demo started.");

app.MapGet("/", () => "FastStartupApi — lightweight startup for fast recovery.");

app.MapGet("/orders/{id:int}", async (int id, AppDbContext db) =>
{
    var order = await db.Orders.FindAsync(id);
    return order is null ? Results.NotFound() : Results.Ok(order);
});

// This project focuses ONLY on fast startup, so the health check stays basic.
app.MapGet("/health", () => Results.Json(new { status = "Healthy" }));

app.Run();

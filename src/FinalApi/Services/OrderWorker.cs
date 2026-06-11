using FinalApi.Data;
using Microsoft.EntityFrameworkCore;

namespace FinalApi.Services;

// Background worker that respects cancellation: it threads the stoppingToken into
// both Task.Delay and the EF Core query, and only swallows the cancellation it
// asked for. This keeps shutdown fast and predictable — a key part of recovery.
public class OrderWorker : BackgroundService
{
    private readonly ILogger<OrderWorker> _logger;
    private readonly IServiceProvider _services;

    public OrderWorker(ILogger<OrderWorker> logger, IServiceProvider services)
    {
        _logger = logger;
        _services = services;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OrderWorker started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                using var scope = _services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var pending = await db.Orders
                    .Where(o => o.Status == "Pending")
                    .CountAsync(stoppingToken);

                _logger.LogInformation("OrderWorker processed a batch. Pending orders: {Count}", pending);

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("OrderWorker is shutting down gracefully.");
        }

        _logger.LogInformation("OrderWorker stopped.");
    }
}

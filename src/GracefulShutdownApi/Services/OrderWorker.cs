using GracefulShutdownApi.Data;
using Microsoft.EntityFrameworkCore;

namespace GracefulShutdownApi.Services;

// GOOD background worker: it honors graceful shutdown.
//
// Why this matters for Quick Recovery:
//   * Shutdown is part of recovery. When the host signals stop, the worker
//     should stop starting new work and let in-flight work cancel cleanly.
//   * The stoppingToken is threaded into Task.Delay AND the EF Core call, so a
//     stop request interrupts them immediately instead of waiting out the delay.
//   * Because it stops fast, deploys/restarts are quick and predictable.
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

        var batch = 0;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                batch++;
                using var scope = _services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // Pass the token to EF Core so the query is cancelled on shutdown.
                var pending = await db.Orders
                    .Where(o => o.Status == "Pending")
                    .CountAsync(stoppingToken);

                // Simulate a long-running batch made of several steps. Each step
                // threads the stoppingToken, so a Ctrl+C interrupts the batch
                // mid-flight instead of waiting for it to finish. This is what
                // makes the graceful exit *visible* on camera.
                const int steps = 10;
                _logger.LogInformation(
                    "OrderWorker starting batch #{Batch} ({Steps} steps). Pending orders: {Count}",
                    batch, steps, pending);

                for (var step = 1; step <= steps; step++)
                {
                    // Pass the token to Task.Delay so a stop request interrupts the wait.
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    _logger.LogInformation("  batch #{Batch}: step {Step}/{Steps} done", batch, step, steps);
                }

                _logger.LogInformation("OrderWorker finished batch #{Batch}.", batch);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Expected during graceful shutdown — only swallow cancellation that we asked for.
            _logger.LogInformation(
                "OrderWorker is shutting down gracefully — abandoning in-flight batch #{Batch} cleanly.",
                batch);
        }

        _logger.LogInformation("OrderWorker stopped.");
    }
}

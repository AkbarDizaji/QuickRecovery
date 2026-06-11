using BadApi.Data;
using Microsoft.EntityFrameworkCore;

namespace BadApi.Services;

// BAD background worker: same batch scenario as GracefulShutdownApi, but it
// IGNORES graceful shutdown.
//
// Why this is bad for Quick Recovery:
//   * It does NOT pass the stoppingToken into Task.Delay OR the EF Core query,
//     so when the host asks it to stop it keeps grinding through the whole
//     10-step batch instead of cancelling in-flight work.
//   * It only checks stoppingToken between batches — far too late — so a stop
//     request mid-batch is effectively ignored.
//   * It swallows every Exception broadly instead of honoring cancellation.
//   * The host has to wait out the ShutdownTimeout (or force-kill the process)
//     on every deploy/restart, which makes recovery slow and unpredictable.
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
        // BAD: the token is only consulted between batches, never inside one.
        while (!stoppingToken.IsCancellationRequested)
        {
            batch++;
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // BAD: no token passed to EF Core, so this query can't be cancelled.
            var pending = await db.Orders
                .Where(o => o.Status == "Pending")
                .CountAsync();

            const int steps = 10;
            _logger.LogInformation(
                "OrderWorker starting batch #{Batch} ({Steps} steps). Pending orders: {Count}",
                batch, steps, pending);

            try
            {
                for (var step = 1; step <= steps; step++)
                {
                    // BAD: ignores cancellation — keeps sleeping out the full
                    // delay even after the host has asked us to stop.
                    await Task.Delay(TimeSpan.FromSeconds(1));
                    _logger.LogInformation("  batch #{Batch}: step {Step}/{Steps} done", batch, step, steps);
                }

                _logger.LogInformation("OrderWorker finished batch #{Batch}.", batch);
            }
            catch (Exception ex)
            {
                // BAD: swallows everything (incl. cancellation) and just loops again.
                _logger.LogError(ex, "Unexpected error in batch #{Batch}", batch);
            }
        }

        _logger.LogInformation("OrderWorker stopped.");
    }
}

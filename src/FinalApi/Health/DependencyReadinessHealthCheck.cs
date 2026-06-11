using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FinalApi.Health;

// Readiness check: fails when a required dependency is unavailable, so the load
// balancer stops routing traffic here — but the process keeps running so it can
// recover. Toggle via "Demo:SimulateDependencyFailure" in appsettings.json.
public class DependencyReadinessHealthCheck : IHealthCheck
{
    private readonly IConfiguration _configuration;

    public DependencyReadinessHealthCheck(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var simulateFailure = _configuration.GetValue<bool>("Demo:SimulateDependencyFailure");

        return Task.FromResult(simulateFailure
            ? HealthCheckResult.Unhealthy("Simulated dependency (database) is unavailable.")
            : HealthCheckResult.Healthy("Dependency (database) is reachable."));
    }
}

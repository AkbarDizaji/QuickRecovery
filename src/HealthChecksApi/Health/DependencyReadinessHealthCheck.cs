using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HealthChecksApi.Health;

// READINESS check: "Is this instance ready to receive traffic right now?"
//
// A readiness check verifies the things the app NEEDS to serve requests:
// its database, caches, downstream services, warm-up state, etc.
// When a dependency is down, readiness should fail so the load balancer
// stops sending traffic here — but the process should keep running (liveness
// stays healthy) so it can recover once the dependency comes back.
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
        // Toggle from appsettings.json: "Demo:SimulateDependencyFailure": true/false
        var simulateFailure = _configuration.GetValue<bool>("Demo:SimulateDependencyFailure");

        if (simulateFailure)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy("Simulated dependency (database) is unavailable."));
        }

        return Task.FromResult(
            HealthCheckResult.Healthy("Dependency (database) is reachable."));
    }
}

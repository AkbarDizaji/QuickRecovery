# QuickRecovery

A small .NET solution that demonstrates four lifecycle and health-check practices
that let a service **recover quickly after a failure or deploy**. The same minimal
Orders API is shown evolving across five projects, each isolating one improvement
so the difference is easy to see when you run them side by side.

The principles come from *Release It!* (Michael Nygard): a service can't avoid
every failure, so it has to recover fast and cleanly.

## What it covers

- **Fast startup** — keep boot work light so restarts and deploys are cheap.
- **Liveness vs. readiness** — separate *"should this process be restarted?"*
  from *"should this instance receive traffic?"*. A dependency outage should fail
  *readiness*, not *liveness*, so an orchestrator doesn't restart a healthy
  process over and over (a restart storm / cascading failure).
- **Graceful shutdown** — stop accepting new work and let in-flight work cancel
  cleanly, because shutdown is part of recovery.

This is intentionally focused on lifecycle and health behavior — no Polly,
retries, or circuit breakers.

## Projects

| Project | Focus | What it shows |
| --- | --- | --- |
| `src/BadApi` | Problematic baseline | Slow startup, a single ambiguous `/health`, and a background worker that ignores shutdown. |
| `src/FastStartupApi` | Fast startup | Removing heavy startup work so recovery is fast. |
| `src/HealthChecksApi` | Liveness vs. readiness | Separate `/health/live` and `/health/ready` probes. |
| `src/GracefulShutdownApi` | Graceful shutdown | A worker and endpoints that honor `CancellationToken`, with a 30s shutdown window. |
| `src/FinalApi` | Complete version | All of the above combined into one clean service. |

Each project is an independent ASP.NET Core Minimal API and runs on its own port.
The domain is duplicated across projects (rather than shared via a library) so each
one stands alone. All projects use the **EF Core InMemory** provider, so **no
database server is required**.

## Requirements

- .NET SDK. The solution targets `net10.0`; the same code works unchanged on
  .NET 8/9 if you change `<TargetFramework>` in each `.csproj`.

## Build

```bash
dotnet build DunkirkQuickRecoveryDemo.slnx
```

## Run

Each project listens on its own port, so they can run side by side.

```bash
dotnet run --project src/BadApi/BadApi.csproj                            # http://localhost:5181
dotnet run --project src/FastStartupApi/FastStartupApi.csproj            # http://localhost:5182
dotnet run --project src/HealthChecksApi/HealthChecksApi.csproj          # http://localhost:5183
dotnet run --project src/GracefulShutdownApi/GracefulShutdownApi.csproj  # http://localhost:5184
dotnet run --project src/FinalApi/FinalApi.csproj                        # http://localhost:5185
```

## Endpoints

| Endpoint | BadApi | FastStartupApi | HealthChecksApi | GracefulShutdownApi | FinalApi |
| --- | :---: | :---: | :---: | :---: | :---: |
| `GET /` | ✅ | ✅ | ✅ | ✅ | ✅ |
| `GET /orders/{id}` | ✅ | ✅ | ✅ | ✅ | ✅ |
| `GET /health` | ✅ (ambiguous) | ✅ (basic) | – | – | – |
| `GET /health/live` | – | – | ✅ | – | ✅ |
| `GET /health/ready` | – | – | ✅ | – | ✅ |

Example:

```bash
curl http://localhost:5183/orders/1
curl -i http://localhost:5183/health/live
curl -i http://localhost:5183/health/ready
```

## Walkthrough

### BadApi — the problem
- Startup blocks for ~5s of simulated heavy work plus a dependency check
  (`Demo:SimulatedStartupDelaySeconds` in `appsettings.json`).
- `GET /health` mixes process health and dependency readiness. With
  `Demo:SimulateDependencyFailure: true` it returns **503** — if this were wired
  as a *liveness* probe, the orchestrator would keep restarting a healthy process.
- Press `Ctrl+C`: the background worker ignores the cancellation token, so
  shutdown is slow.

### FastStartupApi — fast startup
- No artificial delays and no startup dependency calls, so the app is ready almost
  immediately.

### HealthChecksApi — liveness vs. readiness
- `GET /health/live` only checks that the process is alive.
- `GET /health/ready` checks the (simulated) dependency.
- With `Demo:SimulateDependencyFailure: true`, restart and compare:
  - `/health/live` → **200 Healthy** (don't restart me)
  - `/health/ready` → **503 Unhealthy** (don't send me traffic)

### GracefulShutdownApi — clean shutdown
- `OrderWorker` threads `CancellationToken` into `Task.Delay` and the EF Core call.
- Endpoints accept and forward a `CancellationToken`.
- `HostOptions.ShutdownTimeout` is 30s. Press `Ctrl+C` mid-batch and it cancels
  in-flight work and exits immediately instead of waiting out the delay.

### FinalApi — the complete version
- Lightweight startup, split liveness/readiness probes, graceful shutdown, and a
  cancellation-aware worker.

## Configuration flags (`appsettings.json`)

```json
{
  "Demo": {
    "SimulateDependencyFailure": false,
    "SimulatedStartupDelaySeconds": 5
  }
}
```

- `SimulateDependencyFailure` — used by `BadApi` (`/health`), `HealthChecksApi`,
  and `FinalApi` (`/health/ready`) to simulate a downstream/database outage.
- `SimulatedStartupDelaySeconds` — used by `BadApi` to make slow startup visible.

You can also set these as environment variables instead of editing the file:

```bash
Demo__SimulateDependencyFailure=true  dotnet run --project src/BadApi/BadApi.csproj
Demo__SimulatedStartupDelaySeconds=0  dotnet run --project src/BadApi/BadApi.csproj
```

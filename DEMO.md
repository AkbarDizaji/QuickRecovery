# 🎬 Quick Recovery — YouTube Demo Script

A copy-paste, step-by-step recording script. Each act shows the **wrong thing first**,
then the **fix**. Run each command in its own terminal pane.

> **Pro tip:** You can flip the demo flags without editing any file by passing them as
> environment variables. That keeps the camera on the terminal, not on a text editor:
>
> ```bash
> Demo__SimulateDependencyFailure=true  dotnet run --project src/BadApi/BadApi.csproj
> Demo__SimulatedStartupDelaySeconds=0  dotnet run --project src/BadApi/BadApi.csproj
> ```

## Before you hit record (warm-up — do this off camera)

The first `dotnet run` is slow because of JIT/restore. Pre-build once so the demo is snappy:

```bash
dotnet build DunkirkQuickRecoveryDemo.slnx
```

Layout suggestion: **one terminal for the server**, **one terminal for `curl`**.

---

## 🎯 The story in one line

> A service can't avoid every failure — it must **recover fast and cleanly**.
> We'll fix 4 things: **slow startup**, **ambiguous health**, **restart storms**, **dirty shutdown**.

---

# Act 1 — Slow startup ❌ → Fast startup ✅

### ❌ Show the problem (BadApi)

```bash
dotnet run --project src/BadApi/BadApi.csproj
```

🎙️ **Say:** "Watch the clock. The process starts but blocks for ~6 seconds of fake
'heavy work' and a dependency check before it can serve anything."

👀 **Point at** these log lines and the delay:
```
Simulating heavy startup work for 5s (this slows recovery)...
Checking dependency during startup (blocks readiness)...
```

While it's still starting, try to hit it — it won't answer yet:
```bash
curl http://localhost:5181/
```

🎙️ **The pain:** "Every crash and every deploy pays this tax. Recovery is slow."

Stop it with `Ctrl+C` (we'll come back to that pain in Act 3).

### ✅ Show the fix (FastStartupApi)

```bash
dotnet run --project src/FastStartupApi/FastStartupApi.csproj
```

👀 **Point at:** it's ready almost instantly and logs `Quick Recovery demo started.`

```bash
curl http://localhost:5182/orders/1
```

🎙️ **Say:** "No artificial delay, no blocking dependency call at boot. Restarts are now cheap."

Stop with `Ctrl+C`.

---

# Act 2 — Ambiguous health ❌ → Liveness vs readiness ✅  *(the star of the show)*

### ❌ Show the problem (BadApi: one `/health` that means two things)

Start BadApi **simulating a dependency outage**, with the startup delay off so it's quick:

```bash
Demo__SimulateDependencyFailure=true Demo__SimulatedStartupDelaySeconds=0 \
  dotnet run --project src/BadApi/BadApi.csproj
```

```bash
curl -i http://localhost:5181/health
```

👀 **Point at:** `HTTP/1.1 503 Service Unavailable`.

🎙️ **The trap:** "This single `/health` mixes two questions — *is the process alive?*
and *is my dependency up?* If an orchestrator uses THIS as a **liveness** probe, a
dependency blip makes it kill and restart a perfectly healthy process — over and over.
That's a **restart storm**, and it hammers the already-struggling dependency. Cascading failure."

Stop with `Ctrl+C`.

### ✅ Show the fix (HealthChecksApi: two separate probes)

```bash
Demo__SimulateDependencyFailure=true \
  dotnet run --project src/HealthChecksApi/HealthChecksApi.csproj
```

Now run the two probes side by side — **same outage, two different answers**:

```bash
curl -i http://localhost:5183/health/live    # liveness
curl -i http://localhost:5183/health/ready   # readiness
```

👀 **Point at:**
- `/health/live`  → **200 Healthy**  → 🎙️ "Don't restart me, I'm fine."
- `/health/ready` → **503 Unhealthy** → 🎙️ "Don't send me traffic until my dependency recovers."

🎙️ **The payoff:** "The load balancer stops routing here, but the orchestrator does NOT
kill the process. When the dependency comes back, readiness flips green and traffic
returns — no restart storm, no cascade."

**Bonus (optional):** show recovery live — in another terminal, the dependency is 'down'
only because of the env var. Restart without it and `/health/ready` goes green:
```bash
dotnet run --project src/HealthChecksApi/HealthChecksApi.csproj
curl -i http://localhost:5183/health/ready    # now 200 Healthy
```

Stop with `Ctrl+C`.

---

# Act 3 — Dirty shutdown ❌ → Graceful shutdown ✅

### ❌ Show the problem (BadApi worker ignores Ctrl+C)

```bash
Demo__SimulatedStartupDelaySeconds=0 dotnet run --project src/BadApi/BadApi.csproj
```

🎙️ **Say:** "There's a background worker doing a 30-second batch. Watch what happens
when I ask it to stop."

Wait until you see `Starting long-running batch...`, then press **`Ctrl+C`**.

👀 **Point at:** the app hangs — it keeps sleeping out the full delay before dying.

🎙️ **The pain:** "The worker ignores the cancellation token. The host waits out the
shutdown timeout — or force-kills it. Every deploy is slow and risks losing in-flight work."

### ✅ Show the fix (GracefulShutdownApi)

```bash
dotnet run --project src/GracefulShutdownApi/GracefulShutdownApi.csproj
```

🎙️ **Say:** "Same worker, but now the `CancellationToken` is threaded into `Task.Delay`
AND the EF Core query."

👀 **Point at:** each batch logs its progress step-by-step:
```
OrderWorker starting batch #1 (10 steps). Pending orders: 1
  batch #1: step 1/10 done
  batch #1: step 2/10 done
  ...
```

Wait until you're **mid-batch** (say, step 3 or 4), then press **`Ctrl+C`**.

👀 **Point at:** the clean, immediate exit — it cancels the in-flight batch instead of
finishing all 10 steps, and the host reports a clean stop:
```
Application is stopping — signalling hosted services to cancel...
OrderWorker is shutting down gracefully — abandoning in-flight batch #1 cleanly.
OrderWorker stopped.
Application stopped cleanly. Recovery is fast because shutdown is fast.
```

🎙️ **The payoff:** "It stops the instant we ask. Shutdown is part of recovery — fast and clean."

> 📄 Side-by-side code is the money shot here. Show `src/BadApi/Services/OrderWorker.cs`
> (line 29: `await Task.Delay(..)` — no token) vs
> `src/GracefulShutdownApi/Services/OrderWorker.cs` (line 44: `await Task.Delay(.., stoppingToken)`).

---

# Act 4 — Everything together ✅ (FinalApi)

```bash
dotnet run --project src/FinalApi/FinalApi.csproj
```

```bash
curl http://localhost:5185/orders/1
curl -i http://localhost:5185/health/live
curl -i http://localhost:5185/health/ready
```

Then press **`Ctrl+C`** to show the clean shutdown one more time.

🎙️ **Closing line:** "Fast startup, honest health checks, no restart storms, graceful
shutdown. Like Dunkirk — the goal isn't to never get hit, it's to **recover fast and
bring everyone home in good order**."

---

## 📋 Cheat sheet (all ports + key curls)

| Act | Project | Port | Key command |
| --- | --- | --- | --- |
| 1 | BadApi → FastStartupApi | 5181 → 5182 | watch startup time |
| 2 | BadApi → HealthChecksApi | 5181 → 5183 | `curl -i .../health/live` vs `.../health/ready` |
| 3 | BadApi → GracefulShutdownApi | 5181 → 5184 | `Ctrl+C` and watch shutdown |
| 4 | FinalApi | 5185 | all of the above |

**Flip the demo flags via env vars (no file edits):**
```bash
Demo__SimulateDependencyFailure=true     # /health or /health/ready returns 503
Demo__SimulatedStartupDelaySeconds=0     # skip BadApi's slow boot when not demoing it
```

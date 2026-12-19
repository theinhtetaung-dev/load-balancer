# Load Balancer Practical Lab with .NET and YARP

## 1. Project Overview

This lab is a small Layer 7 load-balancing system built with ASP.NET Core controller-based APIs and YARP 2.3.0. One backend project runs as three independent processes. A YARP reverse proxy selects a destination, and an interactive console client produces repeatable traffic and statistics.

## 2. Motivation

Reading about load balancing does not show the short failure window before detection, the difference between readiness and liveness, or why a healthy but slow server is difficult. This project makes those effects visible on one computer.

## 3. Learning Objectives

- Observe request distribution with five built-in YARP policies.
- Compare active and passive health detection.
- Simulate process, readiness, application, and latency failures.
- Distinguish failover from retry and understand the SPOF at the proxy.
- Measure concurrency, latency, P95, throughput, and HTTP outcomes.

## 4. Functional Flow

1. A client calls `http://localhost:5000/api/...`.
2. YARP matches only `/api/{**catch-all}`.
3. The configured policy selects an eligible destination.
4. The backend checks its per-process runtime state, optionally delays, and responds.
5. Active health probes update eligibility independently of normal requests.

## 5. System Architecture

| Component | Address |
|---|---|
| Load Balancer | `http://localhost:5000` |
| WebAPI-1 | `http://localhost:5001` |
| WebAPI-2 | `http://localhost:5002` |
| WebAPI-3 | `http://localhost:5003` |
| MVC Command Center | `http://localhost:5100` |

## 6. Architecture Diagram

```mermaid
flowchart LR
    C[ConsoleClient] --> LB[YARP Load Balancer :5000]
    UI[MVC Command Center :5100] --> LB
    UI --> S1
    UI --> S2
    UI --> S3
    LB --> S1[WebAPI-1 :5001]
    LB --> S2[WebAPI-2 :5002]
    LB --> S3[WebAPI-3 :5003]
```

## 7. Request Flow Diagram

```mermaid
sequenceDiagram
    participant C as Client
    participant L as YARP
    participant B as Selected Backend
    C->>L: GET /api/whoami
    L->>L: Match route and select eligible destination
    L->>B: Preserve method, path and query
    B-->>L: ServerResponse
    L-->>C: Same HTTP response
```

## 8. Health Check Flow Diagram

```mermaid
sequenceDiagram
    participant Y as YARP Active Monitor
    participant B as Backend
    loop Every 5 seconds
        Y->>B: GET /health (2-second timeout)
        alt 2 consecutive failures
            Y->>Y: Mark destination unhealthy
        else successful probe
            Y->>Y: Mark destination healthy
        end
    end
```

## 9. Failure and Recovery Flow Diagram

```mermaid
stateDiagram-v2
    [*] --> Eligible
    Eligible --> DetectionWindow: Process stops or readiness becomes 503
    DetectionWindow --> Excluded: Health policy threshold reached
    Excluded --> Excluded: Continue probing / wait for reactivation
    Excluded --> Eligible: Successful active probe
```

## 10. Tech Stack

- C# and .NET 10
- ASP.NET Core controller-based Web API
- YARP.ReverseProxy 2.3.0
- xUnit and `Microsoft.AspNetCore.Mvc.Testing`
- PowerShell repeatable integration checks

## 11. Project Structure

```text
LoadBalancer.WebAPI1/        Independent backend API running on port 5001
LoadBalancer.WebAPI2/        Independent backend API running on port 5002
LoadBalancer.WebAPI3/        Independent backend API running on port 5003
LoadBalancer.ReverseProxy/   Configuration-based YARP proxy and health-check variants
LoadBalancer.ConsoleClient/  Interactive traffic generator and statistics
LoadBlancer.UI/              Browser command center and API operation gateway
LoadBalancer.Testing/        In-memory backend and summary unit tests
scripts/                     End-to-end integration script
LoadBalancer.slnx
```

## 12. API Endpoints

| Method | Path | Public through proxy | Purpose |
|---|---|---:|---|
| GET | `/api/whoami` | Yes | Identity of selected backend |
| GET | `/api/process` | Yes | Normal business simulation |
| GET | `/api/slow?delayMs=5000` | Yes | Cancellable delay, maximum 30 seconds |
| GET | `/api/error` | Yes | Intentional HTTP 500 |
| GET | `/health` | No | Readiness used by YARP |
| GET | `/health/live` | No | Process liveness |
| GET | `/health/ready` | No | Readiness |
| POST | `/lab/unhealthy` | No | Set readiness false |
| POST | `/lab/healthy` | No | Restore readiness |
| POST | `/lab/slow` | No | Body: `{ "delayMs": 2000 }` |
| POST | `/lab/normal` | No | Clear simulated delay |
| GET | `/lab/status` | No | Current process-local state |

Only `/api/...` is configured in the proxy, so health and management endpoints cannot be reached through port 5000.

## 13. Configuration

`LoadBalancer.ReverseProxy/appsettings.json` contains one route and one cluster. Change `LoadBalancingPolicy` without recompiling. Supported values are:

- `RoundRobin`: rotates evenly through eligible destinations; the default.
- `Random`: chooses a random eligible destination.
- `LeastRequests`: chooses a destination with fewer currently assigned requests. It does not inspect CPU or memory.
- `PowerOfTwoChoices`: samples two destinations and favors the one with fewer assigned requests.
- `FirstAlphabetical`: consistently chooses the eligible destination whose destination ID sorts first.

Use concurrent traffic and make WebAPI-2 slow to make `LeastRequests` and `PowerOfTwoChoices` behavior visible. A short sequential test is not representative because requests finish before the next selection.

### Active and passive modes

The default is active-only. Three overlay files document the switches:

- `appsettings.ActiveOnly.json`
- `appsettings.PassiveOnly.json`
- `appsettings.ActiveAndPassive.json`

Run an overlay by setting the environment after the base file:

```powershell
$env:DOTNET_ENVIRONMENT='PassiveOnly'
dotnet run --project LoadBalancer.ReverseProxy --no-launch-profile -- --urls http://localhost:5000
```

```bash
DOTNET_ENVIRONMENT=PassiveOnly dotnet run --project LoadBalancer.ReverseProxy --no-launch-profile -- --urls http://localhost:5000
```

Active checking uses `/health`, a 5-second interval, a 2-second probe timeout, `ConsecutiveFailures`, threshold 2, and `HealthyAndUnknown` availability.

Passive checking observes actual proxied requests. In YARP 2.3.0, `TransportFailureRate` uses a 60-second detection window, requires at least 5 observations per destination, excludes at a 30% transport-failure rate, and attempts reactivation after 15 seconds. These first three settings are configured in `Program.cs`; reactivation and the policy are in configuration.

Connection refused and connection timeout are transport failures because no valid backend HTTP response arrives. A backend HTTP 500 is an application response, and HTTP 503 is a valid response saying the application is unavailable; neither should be described as a transport failure. Passive detection therefore does not treat every 500/503 as destination failure.

### Timeouts

`HttpRequest.ActivityTimeout` is three seconds. It resets after successful I/O activity; it is not necessarily a total request deadline. A route request timeout would cap total request duration and requires ASP.NET Core request-timeout middleware. A client timeout is independently enforced by `HttpClient`; whichever relevant timeout fires first determines what the observer sees.

## 14. How to Run

Open six terminals from the repository root.

```powershell
dotnet run --project LoadBalancer.WebAPI1
dotnet run --project LoadBalancer.WebAPI2
dotnet run --project LoadBalancer.WebAPI3
dotnet run --project LoadBalancer.ReverseProxy --no-launch-profile -- --urls http://localhost:5000
dotnet run --project LoadBalancer.ConsoleClient
dotnet run --project LoadBlancer.UI
```

The same commands work in Bash. Each command must run in its own terminal. Open `http://localhost:5100` for the browser command center. It sends real traffic through YARP, displays the selected backend, and provides one-click controls for healthy, unhealthy, slow, and normal backend states. Binding is localhost-only by default. The console menu remains available for single, sequential, continuous, concurrent, slow, and application-error tests.

Build and automated checks:

```powershell
dotnet build LoadBalancer.slnx
dotnet test LoadBalancer.Testing/LoadBalancer.Testing.csproj
pwsh -NoProfile -ExecutionPolicy Bypass -File ./scripts/Run-IntegrationTests.ps1
```

## 15. Step-by-Step Testing Guide

Each scenario starts with all four services running unless stated otherwise.

### 1. Normal operation

- Purpose: observe the configured selection policy.
- Steps: select sequential requests in ConsoleClient and send 12 calls.
- Expected: Round Robin repeats WebAPI-1, WebAPI-2, WebAPI-3.
- Observe: distribution and YARP forwarding logs.
- Restore: none.
- Concept: request distribution is performed at the proxy.

### 2. One backend down

- Purpose: see the detection window and failover.
- Steps: start continuous mode, stop WebAPI-2 with Ctrl+C, and continue for at least 15 seconds.
- Expected: some early requests can fail; later requests use Servers 1 and 3.
- Observe: two failed active probes and the destination health-change log.
- Restore: restart WebAPI-2 with its original command.
- Concept: failover affects subsequent requests and cannot protect every in-flight request.

### 3. Two backends down

- Purpose: verify service continuation with one destination.
- Steps: stop Servers 2 and 3 and wait for detection.
- Expected: WebAPI-1 handles subsequent traffic.
- Restore: restart both processes.
- Concept: fault tolerance exists while at least one destination is eligible.

### 4. All backends down

- Purpose: observe the no-destination response.
- Steps: stop all backend processes and wait for health detection.
- Expected: proxy returns HTTP 503.
- Restore: restart all backend processes.
- Concept: a load balancer cannot create backend capacity.

### 5. Server recovery

- Purpose: see automatic re-entry.
- Steps: restart a stopped backend, wait for a successful probe, then send requests.
- Expected: the recovered server appears again without restarting YARP.
- Restore: none.
- Concept: active monitoring continues for excluded destinations.

### 6. Application-level readiness failure

```powershell
curl.exe -X POST http://localhost:5002/lab/unhealthy
curl.exe http://localhost:5002/health/live
curl.exe http://localhost:5002/health/ready
curl.exe -X POST http://localhost:5002/lab/healthy
```

- Expected: liveness stays 200, readiness becomes 503, and YARP eventually excludes WebAPI-2.
- Observe: the process remains alive and lab endpoints remain responsive.
- Restore: call `/lab/healthy`.
- Concept: readiness and liveness answer different questions.

### 7. Slow healthy backend

```powershell
curl.exe -X POST http://localhost:5002/lab/slow -H "Content-Type: application/json" -d '{"delayMs":2000}'
curl.exe -X POST http://localhost:5002/lab/normal
```

On Bash, use `-d '{"delayMs":2000}'`. Run 100 requests with concurrency 20; compare Round Robin with LeastRequests. Health remains 200 because health endpoints do not use the business delay. Restore with `/lab/normal`.

### 8. Request timeout

- Steps: call `curl.exe -i "http://localhost:5000/api/slow?delayMs=5000"`.
- Expected: the idle activity timeout fires near three seconds and YARP returns 504.
- Observe: proxy timeout logs and the difference from the ConsoleClient timeout.
- Restore: none.
- Concept: activity, total deadline, and client timeouts are separate controls.

### 9. Passive failure detection

- Preconditions: start YARP with `DOTNET_ENVIRONMENT=PassiveOnly`.
- Steps: stop WebAPI-2 and send enough requests to give that destination at least five observations inside 60 seconds.
- Expected: connection failures are initially visible, then the 30% policy excludes it; YARP reactivates it after 15 seconds for another trial.
- Observe: actual proxied traffic drives the policy; HTTP 500 alone does not.
- Restore: restart WebAPI-2 and return the environment to `ActiveOnly`.
- Concept: passive checks learn from traffic and may expose failures while gathering evidence.

### 10. Load balancer failure

- Steps: keep backends running and stop the proxy with Ctrl+C.
- Expected: port 5000 is unreachable although direct backend URLs still work.
- Restore: restart LoadBalancer.ReverseProxy.
- Concept: one proxy is a Single Point of Failure (SPOF).

## 16. Expected Results

Exact latency and failure counts vary by machine and timing. Stable expectations are policy-shaped distribution, eventual unhealthy exclusion, automatic active-check recovery, HTTP 503 when no destination is eligible, HTTP 500 preserved from `/api/error`, and HTTP 504 when the activity timeout fires before `/api/slow` responds.

## 17. Main Concepts Learned

Failover means unhealthy destinations are removed from selection for later requests. Retry means resending a failed request. This lab performs failover but intentionally adds no automatic retry. Requests can fail before health detection, and an in-flight connection can fail when its backend stops. Retrying non-idempotent operations can duplicate side effects, so retry needs deliberate method, body replay, deduplication, and timeout policy. Health checks reduce failures; they cannot guarantee zero failures.

ConsoleClient counts latency for all attempts, including failures. A failed attempt without an HTTP response is tracked separately and has `Unknown` server identity. P95 uses the nearest-rank method over measured attempts.

## 18. Known Limitations

- One YARP process is a SPOF.
- Runtime simulation state is memory-only and resets on process restart.
- Health convergence takes time by design.
- No automatic retries, circuit breaker, metrics backend, or distributed deployment.
- The integration script uses fixed waits after health changes; readiness polling is used for startup, while YARP has no public lab-only health-state endpoint to poll.

## 19. Future Improvements

Future work can explore Weighted Round Robin, custom algorithms, Circuit Breaker and Retry patterns, Session Affinity, Connection Draining, Rate Limiting, distributed load balancers, High Availability, reverse-proxy redundancy, Service Discovery, Auto Scaling, Docker and Kubernetes, Prometheus/Grafana monitoring, Distributed Tracing, and the differences between Layer 4 and Layer 7 balancing.

## 20. Notes for Experimentation

Change one variable at a time, keep terminal logs visible, and record both client results and proxy health events. For algorithm comparisons, use the same total request count, concurrency, delay, and timeout. This avoids mistaking workload changes for algorithm behavior.

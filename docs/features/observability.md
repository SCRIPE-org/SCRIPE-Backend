# 🔭 Observability (OpenTelemetry)

> **What it does**: Gives you X-ray vision into your running application — see every request's journey, measure performance, and correlate logs with traces.

---

## Simple Explanation

Imagine your app receives a request: `GET /api/v1/admins`. Without observability, all you have is a log line. With observability, you get:

1. **A Trace** — a timeline showing: middleware → controller → handler → SQL query → response. See exactly where time is spent.
2. **Metrics** — counters: requests/second, average latency, error count, auth failures.
3. **Log Correlation** — every log line includes a `TraceId`. Search it in the dashboard → see the full trace.

```
Without Observability:
  [ERROR] "Something went wrong"  ← Good luck finding what caused this

With Observability:
  [ERROR] TraceId=abc123 SpanId=def456 CorrelationId=a1b2c3d4 "Admin not found"
  → Click TraceId → See the full request timeline
  → Tags: module=Identity, user_id=admin-1, tenant_id=tenant-5, architecture=Monolith
```

---

## Quick Start

### Local Development (No Docker)

Your app sends OTLP to `localhost:4317` by default. Start the Aspire Dashboard:

```bash
docker compose -f docker-compose.observability.yml up -d
```

Then open **http://localhost:18888** — you'll see traces, metrics, and logs from your running app.

### Docker Compose (Monolith or Microservice)

The Aspire Dashboard is already included in both compose files:

```bash
# Monolith
docker compose -f docker-compose.monolith.yml up -d

# Microservice
docker compose up -d
```

Dashboard is always at **http://localhost:18888**.

---

## How It Works Per Mode

### Monolith Mode

```
┌─────────────── Single Process ──────────────────┐
│                                                  │
│  NEXORA (all modules)                           │
│  service.name = "NEXORA"                        │
│  nexora.architecture = "Monolith"               │
│  nexora.module = (detected from route)           │
│    /api/v1/admins   → "Identity"                │
│    /api/v1/orders   → "orders"                  │
│                                                  │
└──────────────────┬───────────────────────────────┘
                   │ OTLP (gRPC)
                   ▼
          ┌─────────────────┐
          │ Aspire Dashboard│
          │  :18888 (UI)    │
          └─────────────────┘
```

- **One service** appears in the dashboard: `NEXORA`
- Module is auto-detected from the URL route
- All traces are in one place

### Microservice Mode

```
┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐
│   Gateway    │  │   Identity   │  │  Inventory   │  │   Orders     │
│ NEXORA       │  │ NEXORA       │  │ NEXORA       │  │ NEXORA       │
│  .Gateway    │  │  .Identity   │  │  .Inventory  │  │  .Orders     │
└──────┬───────┘  └──────┬───────┘  └──────┬───────┘  └──────┬───────┘
       │                 │                 │                 │
       └─────────────────┴─────────────────┴─────────────────┘
                                   │ OTLP (gRPC)
                                   ▼
                          ┌─────────────────┐
                          │ Aspire Dashboard│
                          │  :18888 (UI)    │
                          └─────────────────┘
```

- **Four services** appear: `NEXORA.Gateway`, `NEXORA.Identity`, `NEXORA.Inventory`, `NEXORA.Orders`
- **Distributed tracing**: a request through Gateway → Identity shows as a single connected trace
- MODULE_NAME env var automatically sets the service name
- Each replica gets a unique instance ID (`hostname-PID`)

---

## Configuration

### appsettings.json (Base)

```json
"Observability": {
    "ServiceName": "NEXORA",
    "ExporterType": "OTLP",
    "OtlpEndpoint": "http://localhost:4317",
    "EnableTracing": true,
    "EnableMetrics": true,
    "EnableLogCorrelation": true,
    "TraceSampleRatio": 1.0
}
```

### Settings Reference

| Setting | Description | Default |
|---------|-------------|---------|
| `ServiceName` | Base service name | `"NEXORA"` |
| `ExporterType` | Where to send data | `"OTLP"` (or `"Console"` for raw text) |
| `OtlpEndpoint` | OTLP collector gRPC endpoint | `"http://localhost:4317"` |
| `EnableTracing` | Distributed tracing on/off | `true` |
| `EnableMetrics` | Metrics collection on/off | `true` |
| `EnableLogCorrelation` | TraceId/SpanId in Serilog logs | `true` |
| `TraceSampleRatio` | % of requests traced (0.0–1.0) | `1.0` |
| `ServiceInstanceId` | Unique ID per replica | Auto: `hostname-PID` |
| `Environment` | Deployment environment tag | Auto: `ASPNETCORE_ENVIRONMENT` |

### Environment Presets

| Environment | ExporterType | TraceSampleRatio | OtlpEndpoint |
|-------------|-------------|-----------------|--------------|
| Development | `OTLP` | `1.0` (all) | `http://localhost:4317` (Aspire) |
| Staging | `OTLP` | `1.0` (all) | Your collector |
| Production | `OTLP` | `0.1` (10%) | Grafana Tempo / Datadog / Jaeger |

### Docker Override

In Docker containers, the OTLP endpoint points to the Aspire Dashboard container:
```yaml
- Observability__OtlpEndpoint=http://aspire-dashboard:18889
```

---

## What Gets Instrumented Automatically

| Layer | What's Traced |
|-------|--------------|
| **ASP.NET Core** | Every HTTP request (method, route, status, duration) |
| **HttpClient** | Outgoing HTTP calls (service-to-service in microservice mode) |
| **Entity Framework** | Database queries (SQL statements, duration) |
| **.NET Runtime** | GC pauses, thread pool, memory usage |

### Filtered Out (No Noise)

- `/health/*`, `/swagger/*`, `/hangfire/*`
- `/_*` (SignalR negotiate)
- Static files (paths with `.`)

---

## Custom Metrics

| Metric | Type | Tags |
|--------|------|------|
| `nexora.http.requests.total` | Counter | method, route, status_code |
| `nexora.http.requests.duration` | Histogram (ms) | method, route, status_code |
| `nexora.http.errors.total` | Counter | method, route, status_code |
| `nexora.auth.failures.total` | Counter | method, route, status_code |
| `nexora.signalr.connections.active` | UpDownCounter | — |
| `nexora.mediatr.requests.total` | Counter | handler type |
| `nexora.mediatr.requests.duration` | Histogram (ms) | handler type |

---

## Trace Tags (Span Attributes)

| Tag | Source | When Set |
|-----|--------|----------|
| `nexora.architecture` | `MODULE_NAME` env var | Always |
| `nexora.module` | MODULE_NAME (microservice) or route-detection (monolith) | Always |
| `nexora.correlation_id` | `X-Correlation-ID` header or auto-generated | Before request |
| `nexora.user_id` | JWT `sub` or `UserId` claim | After auth |
| `nexora.tenant_id` | JWT `TenantId` claim or `X-Tenant-ID` header | After auth |
| `deployment.environment` | `ASPNETCORE_ENVIRONMENT` | Resource attribute |
| `service.name` | `NEXORA` (monolith) or `NEXORA.Identity` (microservice) | Resource attribute |
| `service.instance.id` | `hostname-PID` | Resource attribute |

---

## Using Custom Traces in Code

```csharp
using Core.Infrastructure.Observability;

// Simple span
using var activity = NexoraDiagnostics.StartActivity("ProcessOrder");
activity?.SetTag("order.id", request.OrderId);

// Module-specific source
private static readonly ActivitySource _source = NexoraDiagnostics.CreateModuleSource("Orders");
using var activity = _source.StartActivity("CalculateTotal");

// Record custom metrics
NexoraDiagnostics.MediatRRequestCount.Add(1, new TagList { { "handler", "ProcessOrder" } });
```

---

## File Structure

```
Core.Infrastructure/Observability/
├── ObservabilityOptions.cs          # Config (ServiceName, Exporter, SampleRatio, InstanceId)
├── NexoraDiagnostics.cs             # ActivitySource + Meter + 7 pre-defined metrics
├── ObservabilityConfiguration.cs    # DI (monolith/microservice auto-detection)
└── ObservabilityMiddleware.cs       # Tag enrichment + metric recording

Docker:
├── docker-compose.observability.yml # Standalone Aspire Dashboard
├── docker-compose.yml               # Microservice + Aspire Dashboard
└── docker-compose.monolith.yml      # Monolith + Aspire Dashboard
```

---

## Production Setup

### Grafana Tempo (Recommended)

```json
"Observability": {
    "ExporterType": "OTLP",
    "OtlpEndpoint": "http://tempo:4317",
    "TraceSampleRatio": 0.1,
    "Environment": "production"
}
```

### Jaeger

```bash
docker run -d --name jaeger -p 4317:4317 -p 16686:16686 jaegertracing/jaeger:latest
```
```json
"Observability": {
    "ExporterType": "OTLP",
    "OtlpEndpoint": "http://jaeger:4317",
    "TraceSampleRatio": 0.1
}
```

### Datadog / New Relic

Point `OtlpEndpoint` to their OTLP-compatible collector endpoint. They all speak OTLP natively.

# Mono ↔ Micro Architecture Toggle

> Switch between monolith and microservice deployment with a single config value.

## Overview

SCRIPE supports two deployment modes — **Monolith** (all modules in one process) and **Microservice** (modules run as independent services). The switch is **one config value**:

```json
{ "Architecture": { "Mode": "Monolith" } }
```

Change to `"Microservice"` and every component adapts automatically:

| Concern | Monolith | Microservice |
|---------|----------|-------------|
| Communication | Direct AstraFlow calls | HTTP/gRPC via event bus |
| Database | Shared connection string | Per-module connection string |
| Events | InProcess (AstraFlow) | RabbitMQ/message broker |
| Locking | InMemory (SemaphoreSlim) | Redis distributed lock |
| Service Discovery | N/A (all in-process) | Config-based URL mapping |
| Gateway | Not needed | YARP reverse proxy |
| Health Checks | In-process module check | HTTP calls to each service |
| Deployment | Single Docker container | Docker Compose multi-service |

---

## Architecture

```mermaid
graph TB
    subgraph "Configuration"
        CFG["appsettings.json<br/>Architecture.Mode"]
    end

    subgraph "Monolith Mode"
        M_GW[No Gateway]
        M_PROC["Single Process<br/>All Modules In-Process"]
        M_DB[(Shared Database)]
        M_PROC --> M_DB
    end

    subgraph "Microservice Mode"
        MS_GW[YARP Gateway<br/>Reverse Proxy]
        MS_ID[Identity Service<br/>:5001]
        MS_INV[Inventory Service<br/>:5002]
        MS_DB1[(Identity DB)]
        MS_DB2[(Inventory DB)]
        MS_GW --> MS_ID
        MS_GW --> MS_INV
        MS_ID --> MS_DB1
        MS_INV --> MS_DB2
    end

    CFG -->|Monolith| M_PROC
    CFG -->|Microservice| MS_GW
```

---

## Components

### 1. Architecture Options

**File**: `Core.Infrastructure/Architecture/ArchitectureOptions.cs`

```csharp
// Read mode anywhere in the application
var options = serviceProvider.GetRequiredService<IOptions<ArchitectureOptions>>();
if (options.Value.IsMonolith)
{
    // In-process communication
}
else
{
    // Remote HTTP call
}
```

**Config**:
```json
{
  "Architecture": {
    "Mode": "Monolith"    // or "Microservice"
  }
}
```

---

### 2. Service Discovery

**Interface**: `Core.Application/Abstractions/IServiceDiscovery.cs`

```csharp
public interface IServiceDiscovery
{
    string? GetServiceUrl(string moduleName);  // null = in-process
    bool IsRemote(string moduleName);
    IReadOnlyDictionary<string, string> GetAllServices();
}
```

**Config** (only needed for Microservice mode):
```json
{
  "ServiceDiscovery": {
    "Services": {
      "Identity": "https://identity-svc:5001",
      "Inventory": "https://inventory-svc:5002"
    }
  }
}
```

**Usage**:
```csharp
public class CrossModuleService
{
    private readonly IServiceDiscovery _discovery;
    private readonly IHttpClientFactory _httpClientFactory;

    public async Task<UserDto?> GetUserAsync(Guid userId)
    {
        var url = _discovery.GetServiceUrl("Identity");

        if (url is null)
        {
            // Monolith: call directly via AstraFlow
            return await _mediator.Send(new GetUserQuery(userId));
        }

        // Microservice: HTTP call
        var client = _httpClientFactory.CreateClient();
        return await client.GetFromJsonAsync<UserDto>($"{url}/api/v1/users/{userId}");
    }
}
```

---

### 3. Module Registry

**File**: `Core.Infrastructure/Architecture/ModuleRegistry.cs`

Tracks all registered modules. Used by the gateway, health checks, and service discovery.

```csharp
// Register a module (typically in DI setup)
registry.Register("Identity", "/api/v1/identity", "1.0");

// Query registered modules
var allModules = registry.GetAll();
var identity = registry.Get("Identity");
```

---

### 4. Per-Module Database

Modules can use their own database provider and connection string:

```json
{
  "Database": {
    "Provider": "Oracle",
    "ConnectionString": "Data Source=//localhost:1521/XEPDB1;...",
    "Schema": "SCRIPE",
    "Modules": {
      "Inventory": {
        "Provider": "SqlServer",
        "ConnectionString": "Server=.\\Seif;Database=Inventory;...",
        "Schema": null
      },
      "Orders": {
        "Provider": "SqlServer",
        "ConnectionString": "Server=.\\Seif;Database=Orders;...",
        "Schema": null
      }
    }
  }
}
```

**Module registration** (use `AddModuleDatabase`):
```csharp
// In module's DependencyInjection.cs:
services.AddModuleDatabase<OrdersDbContext>(configuration, "Orders");
```

**Schema override** — each module's DbContext controls its own schema:
```csharp
// SQL Server module (no schema needed — uses dbo):
protected override string? Schema => null;

// Oracle module with custom schema:
protected override string? Schema => "HR";

// Oracle module sharing default schema:
// Simply don't override — inherits from BaseDbContext
```

**Provider detection** — `BaseDbContext.DetectProvider()` reads EF's actual `Database.ProviderName`, so conventions (column types, naming) are automatically correct per-module.

**EF Migrations** (per module, in Package Manager Console):
```powershell
Add-Migration Init -Context OrdersDbContext -Project Orders.Infrastructure
Update-Database -Context OrdersDbContext
```

---

### 5. YARP Gateway

**File**: `Host/API/Extensions/GatewayConfiguration.cs`

In Microservice mode, YARP reverse proxy is automatically configured from the service discovery config:

- Routes are built dynamically from `ServiceDiscovery:Services`
- Each module gets its own cluster with health checking
- Active health checks ping `/health/live` every 30 seconds
- Auth headers passed through transparently

In Monolith mode, this is a **complete no-op**.

---

### 6. Module Health Checks

**File**: `Core.Infrastructure/Architecture/ModuleHealthCheck.cs`

The `/health` endpoint reports module status:

**Monolith response**:
```json
{
  "status": "Healthy",
  "checks": [
    { "name": "database", "status": "Healthy" },
    { "name": "modules", "status": "Healthy", "data": {
        "Identity": { "status": "Healthy", "mode": "InProcess", "version": "1.0" }
    }}
  ]
}
```

**Microservice response** (gateway):
```json
{
  "status": "Healthy",
  "checks": [
    { "name": "modules", "status": "Healthy", "data": {
        "Identity": { "status": "Healthy", "mode": "Remote", "version": "1.0" },
        "Inventory": { "status": "Degraded", "error": "Connection refused" }
    }}
  ]
}
```

---

## Docker Compose

### Monolith (Single Container)

```bash
docker compose -f docker-compose.monolith.yml up -d
```

Services: API + SQL Server + Redis

### Microservice (Multi-Container)

```bash
docker compose up -d
```

Services: Gateway + Identity + SQL Server + Redis + RabbitMQ

---

## File Reference

| File | Purpose |
|------|---------|
| `Core.Application/Abstractions/IModuleDescriptor.cs` | Module self-description contract |
| `Core.Application/Abstractions/IServiceDiscovery.cs` | Service discovery interface |
| `Core.Infrastructure/Architecture/ArchitectureOptions.cs` | Mode toggle config |
| `Core.Infrastructure/Architecture/ServiceDiscoveryOptions.cs` | Service URL mapping |
| `Core.Infrastructure/Architecture/ConfigServiceDiscovery.cs` | Config-based discovery implementation |
| `Core.Infrastructure/Architecture/ModuleRegistry.cs` | Central module registry |
| `Core.Infrastructure/Architecture/ModuleHealthCheck.cs` | Module-aware health check |
| `Core.Infrastructure/Database/ModuleDatabaseOptions.cs` | Per-module DB overrides |
| `Host/API/Extensions/GatewayConfiguration.cs` | YARP reverse proxy setup |
| `docker-compose.yml` | Multi-service deployment |
| `docker-compose.monolith.yml` | Single-container deployment |

---

## Related Features

- [Distributed Systems](distributed-systems.md) — Event bus, outbox, locking, sagas, resilience

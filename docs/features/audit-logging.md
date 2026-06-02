# Audit Logging

> Full audit pipeline with entity change tracking, search/filter, and export.

---

## Overview

The audit system captures every significant action in the application — API requests, entity mutations (with old/new value diffs), security events, and login attempts. Audit logs are searchable, filterable, and exportable in CSV, Excel, and PDF formats.

---

## Architecture

```mermaid
flowchart TB
    subgraph "Audit Sources"
        AuditBehavior["AuditBehavior<br/>(AstraFlow Pipeline)"]
        EntityInterceptor["AuditableEntityInterceptor<br/>(EF Core SaveChanges)"]
        ManualLog["IAuditService<br/>(Manual logging)"]
        RequestLog["RequestLoggingMiddleware<br/>(HTTP requests)"]
    end
    
    subgraph "Processing"
        AuditService[AuditService]
        AuditHub[AuditHub<br/>(SignalR)]
    end
    
    subgraph "Storage"
        DB[(AuditLog Table)]
    end
    
    AuditBehavior --> AuditService
    EntityInterceptor --> AuditService
    ManualLog --> AuditService
    RequestLog --> AuditService
    AuditService --> DB
    AuditService --> AuditHub
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/audit/logs` | `audit.view` | Paginated audit logs |
| `GET` | `/api/audit/logs/{id}` | `audit.view` | Log detail (with change diff) |
| `GET` | `/api/audit/export` | `audit.export` | Export logs (CSV/Excel/PDF) |

---

## Audit Pipeline Components

### 1. AuditBehavior (AstraFlow Pipeline)

Wraps every command handler to capture:
- **Who**: Admin ID from JWT
- **What**: Command name and parameters
- **When**: Timestamp
- **Result**: Success or failure

```csharp
public class AuditBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    public async Task<TResponse> Handle(TRequest request, ...)
    {
        // Log before
        var auditEntry = CreateEntry(request);
        
        // Execute handler
        var response = await next();
        
        // Log result
        auditEntry.SetResult(response);
        await _auditService.LogAsync(auditEntry);
        
        return response;
    }
}
```

### 2. AuditableEntityInterceptor (EF Core)

Intercepts `SaveChangesAsync()` to track entity changes:
- **Created**: Captures all new field values
- **Modified**: Captures old → new value diffs
- **Deleted**: Captures all values at time of deletion

Automatically sets `CreatedBy`, `CreatedAt`, `ModifiedBy`, `ModifiedAt` on all auditable entities.

### 3. IAuditService (Manual Logging)

For events that aren't command-based:

```csharp
public interface IAuditService
{
    Task LogAsync(AuditLogEntry entry, CancellationToken ct);
    Task LogLoginAttemptAsync(string username, bool success, bool isAdmin, string? reason, CancellationToken ct);
    Task LogSecurityEventAsync(string eventType, string description, CancellationToken ct);
}
```

### 4. RequestLoggingMiddleware

Logs every HTTP request:
- Method, path, status code
- Response time
- Client IP, User-Agent

---

## AuditLog Entity

| Field | Description |
|-------|-------------|
| `Id` | Unique log ID |
| `Timestamp` | When the event occurred |
| `EventType` | Category (Login, CRUD, Security, etc.) |
| `Action` | Specific action (Create, Update, Delete, LoginSuccess, etc.) |
| `EntityType` | Entity name (Admin, Role, Tenant, etc.) |
| `EntityId` | Affected entity ID |
| `AdminId` | Who performed the action |
| `AdminName` | Admin username (for display) |
| `OldValues` | JSON of previous values (for updates) |
| `NewValues` | JSON of new values |
| `ChangedFields` | List of fields that changed |
| `IpAddress` | Client IP |
| `UserAgent` | Browser/device info |
| `AdditionalData` | JSON for extra metadata |

---

## Frontend Integration

### Module Structure

```
modules/system/audit/
├── src/
│   ├── data/repositories/      # AuditRepository
│   └── presentation/
│       ├── viewmodels/
│       │   └── useAuditLogViewModel.ts
│       ├── views/
│       │   └── AuditLogView.tsx
│       └── components/
│           ├── AuditLogTable.tsx
│           ├── AuditLogDetail.tsx        # Change diff viewer
│           └── AuditLogFilters.tsx
```

### Audit Log Detail

The detail view shows:
- Event metadata (who, when, what)
- Side-by-side diff of old → new values (for entity changes)
- JSON viewer for additional data

---

## Related Features

- [Dashboard & Analytics](dashboard-analytics.md) — Audit data powers dashboard charts
- [Authentication](authentication.md) — Login events logged
- [Admin Management](admin-management.md) — Admin CRUD events logged

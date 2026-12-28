# SCRIPE-Backend

[![License: Proprietary](https://img.shields.io/badge/License-Proprietary-111827.svg)](./LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](https://dotnet.microsoft.com/)
[![AstraFlow](https://img.shields.io/badge/AstraFlow-central%20versions-0ea5e9.svg)](./Directory.Packages.props)

> **.NET 10 Modular Monolith** — DDD · AstraFlow CQRS · 21 Sovereign Modules · 5-Layer PBAC · Multi-Database (SQL Server, PostgreSQL, Oracle) with Row-Level Security (RLS)

---

## Quick Start

From the **SCRIPE monorepo root** (recommended):

```bash
scripe db update --all
scripe db seed --dev
scripe dev backend
```

Or directly inside `SCRIPE-Backend/`:

```bash
dotnet restore SCRIPE-Backend.slnx
dotnet run --project src/Host/API/API.csproj
```

Configure development credentials via `dotnet user-secrets` or `appsettings.Secrets.json` (gitignored) — never commit credentials or use hardcoded passwords in production.

---

## Architecture

Each business module follows a strict **3-Project Clean Architecture** layout with zero cross-module EF Core navigation properties or foreign keys:

```text
src/
├── Core/
│   ├── Core.Domain/              # AuditableEntity, value objects, domain interfaces
│   ├── Core.Application/         # AstraFlow CQRS pipeline, behaviors, PBAC, idempotency
│   └── Core.Infrastructure/      # Multi-DB providers, RLS, AES-GCM crypto, Outbox/Inbox
├── Modules/                      # 21 Sovereign Modules (<Module>.Domain / .Application / .Infrastructure)
└── Host/
    └── API/                      # Entry point, versioned REST controllers (/api/v1/...), SignalR
```

### Key Architectural Invariants

- **AstraFlow CQRS + `Result<T>`:** Commands (`ICommand<T>`) and Queries (`IQuery<Result<T>>`) return `Result<T>` — zero `MediatR`, `AutoMapper`, or exception-driven control flow.
- **5-Layer Security Posture:** `[BelongsToModule]`, `[Resource]`, `[PermissionRequired]`, EF Core tenant filters + Multi-DB RLS, `[AuditRedacted]` + FLS, `EncryptedGuidModelBinder` / `IIdEncryptionService`, and `CsvFormulaGuard`.
- **3-TX Idempotency & Outbox/Inbox:** Mutating commands implement `IIdempotentCommand` (`IdempotencyContext.ResolveAmbientKey`) and `IRequireFeature`, paired with transactional Outbox/Inbox messaging.
- **Multi-DB Parity:** Identical schema and migration parity across **SQL Server**, **PostgreSQL**, and **Oracle**.

---

## 21 Sovereign Backend Modules

| Domain Group | Modules |
|---|---|
| **Platform Core & Access** | `Identity`, `OrganizationCore`, `Contacts`, `Entitlements`, `Compliance` |
| **Commercial & Operations** | `CRM`, `CatalogPricing`, `Finance`, `Hrms`, `WorkManagement` |
| **Extensibility & Content** | `CustomFields`, `Plugins`, `Marketplace`, `Integrations`, `Communication`, `Media` |
| **Data, Insights & Vertical** | `Analytics`, `DataTransfer`, `SportsCore`, `Venue`, `Academy` |

---

## Multi-Database & RLS Lifecycle

```bash
# Check migration status & verify zero model drift across all 3 providers
scripe db status --all
scripe db diff --all-providers

# Apply migrations & verify Multi-DB Row-Level Security
scripe db update --all
scripe db rls status --all
scripe db rls verify --all
```

---

## Verification & Quality Gates

```bash
scripe build backend
scripe test backend
scripe arch-check --target backend
```

*(Direct solution test run: `dotnet test SCRIPE-Backend.slnx --configuration Release`.)*

---

## Governance & Licensing

**Proprietary & Confidential** — Copyright (c) 2025-2026 SCRIPE. All rights reserved.  
This repository is closed-source commercial software; see [LICENSE](./LICENSE) for full terms.

- [Security Policy](./SECURITY.md)
- [Contributing Guide](./CONTRIBUTING.md)
- [Engineering Code of Conduct](./CODE_OF_CONDUCT.md)

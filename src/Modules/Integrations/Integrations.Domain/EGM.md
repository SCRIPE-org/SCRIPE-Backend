# Integrations.Domain

## Overview
Domain entities, repository interface, and search specification for API key management, usage telemetry, and external integrations (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `ApiKey`, `ApiKeyUsageLog`, `ApiKeyDailyStats`, `ApiKeyScopeChangeLog`, `Integration`
- **Interfaces (`./Interfaces/`)**: `IIntegrationRepository`
- **Specifications (`./Specifications/`)**: `IntegrationSearchSpec`

## Invariants
- **Tenant Ownership & Child Denormalization**: `ApiKey` and its child telemetry/audit entities (`ApiKeyUsageLog`, `ApiKeyDailyStats`, `ApiKeyScopeChangeLog`) carry non-nullable `Guid TenantId` (`StrictTenant`) for direct B-tree-indexed DB-RLS isolation without parent `EXISTS` joins.
- **Shared Core Webhook Aggregates**: `WebhookSubscription` and `WebhookDeliveryLog` live in `Core.Domain.Entities` so cross-module event publishers remain decoupled from Integrations while persistence is owned by `IntegrationsDbContext`.
- **Zero Peer Dependencies**: `Integrations.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and contracts persisted by `IntegrationsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Integrations.Application.Tests/Integrations.Application.Tests.csproj`

# Plugins.Domain

## Overview
Domain entities, lifecycle enums, domain events, repository contracts, and specifications for the SCRIPE plugin ecosystem (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `PluginDefinition`, `PluginVersion`, `PluginInstallation`, `PluginPermissionGrant`, `PluginDataStore`, `PluginApiKey`, `PluginWebhookSubscription`, `PluginExecutionLog`
- **Enums (`./Enums/`)**: `PluginTier`, `PluginScope`, `PluginStatus`, `InstallationStatus`
- **Events (`./Events/`)**: `PluginEvents.cs`
- **Interfaces (`./Interfaces/`)**: `IPluginRepositories.cs` (`IPluginDefinitionRepository`, `IPluginVersionRepository`, `IPluginInstallationRepository`, `IPluginDataStoreRepository`, `IPluginExecutionLogRepository`, `IPluginWebhookSubscriptionRepository`, `IPluginApiKeyRepository`)
- **Specifications (`./Specifications/`)**: `PluginSpecifications.cs`

## Invariants
- **Catalog vs. Strict Tenant Runtime Isolation**: `PluginDefinition` (`HybridGlobalInheritedRead` on `DeveloperTenantId` + `Status = 4` published public read) and `PluginVersion` (`ChildParentScoped`) fence drafts and all writes to the owning developer or platform scope, while every tenant installation artifact (`PluginInstallation`, `PluginPermissionGrant`, `PluginDataStore`, `PluginApiKey`, `PluginWebhookSubscription`, `PluginExecutionLog`) carries non-nullable `Guid TenantId` (`StrictTenant`).
- **Zero Peer Dependencies**: `Plugins.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, events, and contracts persisted by `PluginsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Plugins.Application.Tests/Plugins.Application.Tests.csproj`

# Plugins.Application

## Overview
AstraFlow CQRS commands, queries, validators, lifecycle event handlers, token exchange port, and webhook/entity catalogs for Plugins (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddPluginsApplication` — registers `IWebhookEventCatalog` (`PluginsWebhookEventCatalog`), assembly FluentValidation validators, `IEntityTypeCatalog` (`PluginsEntityTypeCatalog`), and `IEntityExistenceChecker` (`PluginsEntityExistenceChecker`)
- **Abstractions (`./Abstractions/`)**: `IPluginsUnitOfWork`, `IPluginTokenService`
- **Commands (`./Commands/`)**: Definition lifecycle (`PublishPluginDefinitionCommand`, `DeprecatePluginDefinitionCommand`, `DeletePluginDefinitionCommand`), tenant installation lifecycle (`InstallPluginCommand`, `ActivatePluginCommand`, `DeactivatePluginCommand`), permissions (`GrantPluginPermissionCommand`), KV data store (`SetPluginDataCommand`, `DeletePluginDataCommand`), and Tier-2 authentication (`ExchangePluginTokenCommand`) with dedicated FluentValidation validators
- **Queries, Events, DTOs & Services (`./Queries/`, `./Events/`, `./DTOs/`, `./Validators/`, `./Services/`)**: `PluginQueries.cs`, `PluginQueryHandlers.cs`, `PluginLifecycleEventHandlers.cs`, `PluginDTOs.cs`, `PluginValidators.cs`, `PluginsEntityExistenceChecker`

## Invariants
- **Least-Privilege Token Exchange**: `ExchangePluginTokenCommandHandler` validates active installation status and API key hash before minting short-lived tenant-scoped JWTs via `IPluginTokenService`.
- **Permission-Gated Installation**: Tenant plugin activation requires explicit `PluginPermissionGrant` approval matching the version manifest.
- **Zero Peer Dependencies**: `Plugins.Application.csproj` references only `Plugins.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists plugin catalog, installation, grant, and KV store mutations through `IPluginsUnitOfWork`; emits lifecycle events registered in `PluginsWebhookEventCatalog`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Plugins.Application.Tests/Plugins.Application.Tests.csproj`

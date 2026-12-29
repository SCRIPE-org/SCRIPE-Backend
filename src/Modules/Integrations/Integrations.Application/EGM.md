# Integrations.Application

## Overview
AstraFlow CQRS commands, queries, validators, DTOs, compile-time mappings, and entity-registry services for API keys and integrations (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddIntegrationsApplication` — registers `IEntityTypeCatalog` (`IntegrationsEntityTypeCatalog`) and `IEntityExistenceChecker` (`IntegrationsEntityExistenceChecker`)
- **Abstractions (`./Abstractions/`)**: `IIntegrationsUnitOfWork`
- **Commands (`./Commands/`)**: `CreateApiKeyCommand`, `UpdateApiKeyCommand`, `RotateApiKeyCommand`, `RevokeApiKeyCommand`, `DeleteApiKeyCommand` (with matching FluentValidation validators), plus `IntegrationCommands.cs` (`CreateIntegrationCommandHandler`, `UpdateIntegrationCommandHandler`, `DeleteIntegrationCommandHandler` and validators)
- **Queries (`./Queries/`)**: `GetApiKeysQuery`, `GetApiKeyByIdQuery`, `GetApiKeyStatsQuery`, `GetApiKeyActivityQuery`, `GetApiKeyChartDataQuery`, `IntegrationQueries.cs` (`GetIntegrationsQueryHandler`, `GetIntegrationByIdQueryHandler`)
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: `ApiKeyResponse`, `ApiKeyDetailResponse`, `ApiKeyStatsResponse`, `ApiKeyActivityEntry`, `ApiKeyChartDataPoint`, `IntegrationResponse`, `IntegrationListResponse`, `CreateIntegrationRequest`, `UpdateIntegrationRequest`, `IntegrationMaps.cs`

## Invariants
- **API key expiry**: Omit `ExpiryDays` or send `null` for no expiration. A supplied duration must be positive and produce a representable future UTC timestamp. Expiry is calculated from the UTC instant sampled before credential generation. The audit layer stamps CreatedAt separately when it saves the record. Invalid durations fail validation before generating a credential or saving a key.
- **Secret Rotation & Revocation Discipline**: Editing settings or scopes and rotating a key require a key in the current tenant that is neither revoked nor expired. At the UTC deadline, the key is expired. An edit denied at this check does not stage a permission history entry or save changes. Metadata reads and explicit retirement remain separate. API key creation and rotation return plaintext secret material once only while persisting hashed key material. The issuance result omits both the credential and record ID from string formatting. Its JSON response remains sensitive and must never be logged or cached. Only metadata is returned by list and detail reads. Scope mutations record immutable `ApiKeyScopeChangeLog` entries.
- **Validation & Entity Existence Integrity**: Every mutating command pairs with a FluentValidation validator; `IntegrationsEntityExistenceChecker` validates cross-module references via `IEntityExistenceChecker`.
- **Zero Peer Dependencies**: `Integrations.Application.csproj` references only `Integrations.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists API key lifecycle changes and integration records through `IIntegrationsUnitOfWork`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Integrations.Application.Tests/Integrations.Application.Tests.csproj`

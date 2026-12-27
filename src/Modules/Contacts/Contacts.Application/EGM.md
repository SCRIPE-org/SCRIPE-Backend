# Contacts.Application

> **Scope:** `SCRIPE-Backend/src/Modules/Contacts/Contacts.Application/` · **Classification:** `Peanut (Component)`

## Overview
AstraFlow CQRS commands, queries, lookup/audit reader ports, FluentValidation validators, compile-time mappings, and cross-module entity lookup providers for `Contacts` (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddContactsApplication` — registers `IEntityTypeCatalog` (`ContactsEntityTypeCatalog`), `IEntityExistenceChecker` (`ContactsEntityExistenceChecker`), and `IEntityLookupProvider` (`PersonProfileLookupProvider`, `OrganizationProfileLookupProvider`).
- **Abstractions (`./Abstractions/`)**: `IContactsUnitOfWork`, `IContactTenantUsageStore`, `IContactLookupReader`, `IContactEntityLookupReader`, `IContactIdentityAuditReader`.
- **Commands (`./Commands/`)**: Create/Update/Delete commands, handlers, and validators across `Contact`, `PersonProfile`, `OrganizationProfile`, `ContactRole`, `ContactPoint`, `ContactRelationship`, `ContactMergeCandidate`, composite `CreatePersonCommand` / `CreateOrganizationCommand`, `BackfillContactLookupSearchTermsCommand`, and `[IdempotencyExempt]` wire-boundary `*WireCommand` delegates (`ContactWireCommands.cs` / `ContactRootWireCommandHandlers.cs` / `ContactChildWireCommandHandlers.cs` / `ContactMergeWireCommandHandlers.cs` with `EncryptedReferenceIdParser`) that resolve encrypted body-DTO IDs fail-closed (`ErrorCodes.InvalidId`) and encrypt created IDs while preserving `Result.IsReplay()`.
- **Queries (`./Queries/`)**: List/GetById queries for all 7 contact entities plus `GetContactProfileByIdQueryHandler`, `GetContactLookupQuery`, and `GetContactIdentityAuditQueryHandler`.
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: Request/response DTOs and AstraFlow compile-time `*Maps.cs` rules.

## Invariants
- **Auto-Discovered Mappers Only**: `IObjectMappingRule` classes in `Contacts.Application` are auto-discovered by `AddAstraFlowMapper` via assembly scanning; manual registration triggers `AFD301`.
- **Unified Hyphenated FLS Resource Keys (R-01)**: All `IBlanketRestrictedWrite` commands declare one of the 7 exact hyphenated keys (`contacts`, `person-profiles`, `organization-profiles`, `contact-roles`, `contact-relationships`, `contact-points`, `merge-candidates`), matching controller `[Resource(...)]` and `ContactsPermissionProvider`.
- **Pre-Cutover Receipt Replay (`N2-02-V11`)**: `CreatePersonCommand`, `CreateOrganizationCommand`, and `CreateContactPointCommand` persist canonical P03 `RequestHash` on new writes and match either canonical or exact pre-cutover property-name hashes (`LegacyPreCutoverRequestHash`) in constant time via `MatchesReceiptHash` without weakening `409 Conflict` detection on semantic diffs.
- **Cross-Module Entity Registry Integration**: `ContactsEntityExistenceChecker` and `ContactsEntityTypeCatalog` cover all 7 `contacts.*` entity keys; person and organization pickers resolve via `PersonProfileLookupProvider` and `OrganizationProfileLookupProvider`.
- **Zero Peer Dependencies**: `Contacts.Application.csproj` references only `Contacts.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists contact master data, relationships, contact points, and search term backfills through `IContactsUnitOfWork` and updates quota usage via `IContactTenantUsageStore` / `IQuotaCounterService` (`QuotaResourceTypes.Contact`).

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Contacts.Application.Tests/Contacts.Application.Tests.csproj -c Release`

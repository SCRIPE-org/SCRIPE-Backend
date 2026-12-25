# PartyKernel.Application

## Overview
AstraFlow CQRS commands, queries, lookup/audit reader ports, FluentValidation validators, compile-time mappings, and cross-module entity lookup providers for PartyKernel (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddPartyKernelApplication` — registers `IEntityExistenceChecker` (`PartyKernelEntityExistenceChecker`) and `IEntityLookupProvider` (`PartyPersonLookupProvider`, `PartyOrganizationLookupProvider`)
- **Abstractions (`./Abstractions/`)**: `IPartyKernelUnitOfWork`, `IPartyTenantUsageStore`, `IPartyContactLookupReader`, `IPartyEntityLookupReader`, `IPartyIdentityAuditReader`
- **Commands (`./Commands/`)**: Create/Update/Delete commands, handlers, and validators for `Party`, `PartyPerson`, `PartyOrganization`, `PartyRole`, `ContactPoint`, `PartyRelationship`, `MergeCandidate`, composite `CreatePersonCommand` / `CreateOrganizationCommandHandler`, and `BackfillPartyLookupSearchTermsCommand`
- **Queries (`./Queries/`)**: List/GetById queries for all 7 party entities plus `GetPartyProfileByIdQueryHandler`, `GetPartyContactLookupQuery` / `GetPartyContactLookupQueryHandler`, and `GetPartyIdentityAuditQueryHandler`
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: Request/response DTOs and AstraFlow compile-time `*Maps.cs` (`PartyMaps`, `PartyPersonMaps`, `PartyOrganizationMaps`, `PartyRoleMaps`, `ContactPointMaps`, `PartyRelationshipMaps`, `MergeCandidateMaps`)

## Invariants
- **Auto-Discovered Mappers Only**: `IObjectMappingRule` classes in `PartyKernel.Application` are auto-discovered by `AddAstraFlowMapper` via assembly scanning; manual registration in `DependencyInjection.cs` triggers `AFD301` duplicate-pair startup failure.
- **Cross-Module Entity Registry Integration**: `PartyKernelEntityExistenceChecker` answers existence checks for all 7 party entity keys declared in `CoreEntityTypeCatalog`; person and organization pickers resolve via `PartyPersonLookupProvider` and `PartyOrganizationLookupProvider`.
- **Zero Peer Dependencies**: `PartyKernel.Application.csproj` references only `PartyKernel.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists party master data, relationships, contact points, and search term backfills through `IPartyKernelUnitOfWork` and updates quota usage via `IPartyTenantUsageStore`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj`

# PartyKernel.Domain

## Overview
Canonical party domain entities, create-receipt primitives, enums, repository contracts, and Ardalis search specifications (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `Party`, `PartyPerson`, `PartyOrganization`, `PartyRole`, `ContactPoint`, `PartyRelationship`, `MergeCandidate`, `PartyTenantUsage`, `PartyPersonCreateReceipt`, `PartyOrganizationCreateReceipt`, `ContactPointCreateReceipt`
- **Enums (`./Enums/`)**: `PartyType`, `PartyRoleType`, `PartyRelationshipType`, `ContactPointType`, `MergeCandidateStatus`
- **Interfaces (`./Interfaces/`)**: `IPartyRepository`, `IPartyPersonRepository`, `IPartyOrganizationRepository`, `IPartyRoleRepository`, `IContactPointRepository`, `IPartyRelationshipRepository`, `IMergeCandidateRepository`, `IPartyPersonCreateReceiptRepository`, `IPartyOrganizationCreateReceiptRepository`, `IContactPointCreateReceiptRepository`
- **Specifications (`./Specifications/`)**: `PartySearchSpec`, `PartyPersonSearchSpec`, `PartyOrganizationSearchSpec`, `PartyRoleSearchSpec`, `ContactPointSearchSpec`, `PartyRelationshipSearchSpec`, `MergeCandidateSearchSpec`

## Invariants
- **Typed Party Specialization**: Every `Party` declares a `PartyType` (`Person` or `Organization`) backed by its corresponding typed profile (`PartyPerson` or `PartyOrganization`) sharing the same `TenantId`.
- **Disjoint Principal Links**: `Party` exposes separate optional logical references `LinkedUserId` (operational `Identity.User`, renamed from `linked_admin_id`) and `LinkedCustomerAccountId` (customer `Identity.CustomerAccount`), with zero cross-module EF FKs.
- **Strict Tenant Receipts & Usage Counters**: `PartyTenantUsage` and the three `*CreateReceipt` entities enforce non-nullable `Guid TenantId` (`StrictTenant`) for atomic quota tracking and duplicate-creation prevention.
- **Zero Peer Dependencies**: `PartyKernel.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and contracts persisted by `PartyKernelDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj`

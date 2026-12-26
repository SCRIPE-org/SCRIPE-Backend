# Contacts.Domain

> **Scope:** `SCRIPE-Backend/src/Modules/Contacts/Contacts.Domain/` · **Classification:** `Peanut (Component)`

## Overview
Canonical contact master-data domain entities, create-receipt primitives, ordinal-preserving enums, repository contracts, and Ardalis search specifications (`net10.0`).

## Interface (Code-Grounded Symbols)
- **Entities (`./Entities/`)**:
  - `Contact` — Root canonical aggregate (`ContactType`, optional `LinkedUserId`, optional `LinkedCustomerAccountId`, `RowVersion`, immutable-owner `TenantId`, `[AuditRedacted]` sensitive attributes)
  - `PersonProfile` — 1:0..1 person specialization (`PK: Id`, unique `FK: ContactId`, `RaiseDeletedEvent` emitting `EntityDeletedEvent("contacts.person", Id, TenantId, wasSoftDeleted)`)
  - `OrganizationProfile` — 1:0..1 organization specialization (`PK: Id`, unique `FK: ContactId`)
  - `ContactRole`, `ContactPoint`, `ContactRelationship` (`SourceContactId`, `TargetContactId`), `ContactMergeCandidate` (`PrimaryContactId`, `DuplicateContactId`)
  - `ContactTenantUsage`, `PersonProfileCreateReceipt`, `OrganizationProfileCreateReceipt`, `ContactPointCreateReceipt`
- **Enums (`./Enums/`)**:
  - `ContactType` (`Person = 0`, `Organization = 1`)
  - `ContactRoleType` (`Customer = 0` .. `AcademyOrganization = 5`), `ContactRelationshipType` (`Guardian = 0` .. `Partner = 8`), `ContactPointType` (`Email = 0` .. `Other = 3`), `MergeCandidateStatus` (`Pending = 0` .. `Merged = 3`)
- **Interfaces (`./Interfaces/`)**: `IContactRepository`, `IPersonProfileRepository`, `IOrganizationProfileRepository`, `IContactRoleRepository`, `IContactPointRepository`, `IContactRelationshipRepository`, `IMergeCandidateRepository`, `IPersonProfileCreateReceiptRepository`, `IOrganizationProfileCreateReceiptRepository`, `IContactPointCreateReceiptRepository`
- **Specifications (`./Specifications/`)**: `ContactSearchSpec`, `PersonProfileSearchSpec`, `OrganizationProfileSearchSpec`, `ContactRoleSearchSpec`, `ContactPointSearchSpec`, `ContactRelationshipSearchSpec`, `MergeCandidateSearchSpec`

## Invariants
- **Typed Contact Specialization & Subtype ID Separation**: Every `Contact` declares a `ContactType` (`Person = 0` or `Organization = 1`) backed by its corresponding 1:0..1 typed profile (`PersonProfile` or `OrganizationProfile`) sharing the same `TenantId` via unique `ContactId`; subtype PKs (`PersonProfile.Id`, `OrganizationProfile.Id`) are never equated with canonical `Contact.Id`.
- **Immutable Persisted Enum Ordinals**: All 5 domain enums preserve exact underlying integer ordinals across SQL Server, PostgreSQL, and Oracle so zero persisted enum columns drift during in-place schema transfer.
- **Disjoint Principal Link Invariant**: `Contact.LinkedUserId` (operational `Identity.User`) and `Contact.LinkedCustomerAccountId` (customer `Identity.CustomerAccount`) are optional logical `Guid?` references with zero cross-module EF FKs and fail-closed cross-principal validation.
- **Strict Tenant Receipts & Usage Counters**: `ContactTenantUsage` and the three `*CreateReceipt` entities enforce non-nullable `Guid TenantId` (`StrictTenant`) for atomic quota tracking (`CK_contact_tenant_usages_used_nonnegative`) and duplicate-creation prevention.
- **Zero Peer Dependencies**: `Contacts.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, domain events, specifications, and repository contracts persisted by `ContactsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Contacts.Application.Tests/Contacts.Application.Tests.csproj -c Release`

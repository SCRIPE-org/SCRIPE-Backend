# PartyKernel Blueprint

## System Overview
Sovereign canonical party master-data module (`net10.0`) managing persons, organizations, roles, contact points, inter-party relationships, deduplication merge candidates, versioned lookup search indexing, CRM party seams, and Data Exchange Studio import/export.

## Subdirectories & System Boundaries
- **PartyKernel.Domain**: [./PartyKernel.Domain/EGM.md](./PartyKernel.Domain/EGM.md) - Domain entities (`Party`, `PartyPerson`, `PartyOrganization`, `PartyRole`, `ContactPoint`, `PartyRelationship`, `MergeCandidate`, `PartyTenantUsage`, create-receipt entities), enums, repository interfaces, and search specifications.
- **PartyKernel.Application**: [./PartyKernel.Application/EGM.md](./PartyKernel.Application/EGM.md) - AstraFlow CQRS commands/queries, lookup/audit readers (`IPartyContactLookupReader`, `IPartyEntityLookupReader`, `IPartyIdentityAuditReader`, `IPartyTenantUsageStore`), `PartyPersonLookupProvider`, `PartyOrganizationLookupProvider`, `PartyKernelEntityExistenceChecker`, and `BackfillPartyLookupSearchTermsCommand`.
- **PartyKernel.Infrastructure**: [./PartyKernel.Infrastructure/EGM.md](./PartyKernel.Infrastructure/EGM.md) - Multi-provider `PartyKernelDbContext` (`"partykernel"` schema with automatic `PartyLookupSearchTerm` sync), cross-module contracts (`IPartyReader`, `IPartyKernelContract`, `ICrmPartyReadService`, `ICrmPartyWriteFacade`), batch deduplication/provisioning engines, 3 Data Exchange providers, PBAC/menu/feature providers, and `PartyKernelSoftDeleteCleanupJob`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"partykernel"` schema via `PartyKernelDbContext` (`SqlServerPartyKernelDbContext`, `OraclePartyKernelDbContext`, `PostgreSqlPartyKernelDbContext`, 15 mapped entities across all 3 providers, 15/15 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (4)**: `ContactPointCreateReceipt` (`contact_point_create_receipts`), `PartyOrganizationCreateReceipt` (`party_organization_create_receipts`), `PartyPersonCreateReceipt` (`party_person_create_receipts`), `PartyTenantUsage` (`party_tenant_usages`) — non-nullable `Guid TenantId`.
- **`HybridStrict` (8, nullable `Guid? TenantId`)**: `ContactPoint` (`contact_points`), `MergeCandidate` (`merge_candidates`), `Party` (`parties`), `PartyOrganization` (`party_organizations`), `PartyPerson` (`party_people`), `PartyRelationship` (`party_relationships`), `PartyRole` (`party_roles`), `PartyLookupSearchTerm` (`PartyLookupSearchTerms`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth / Guest Lookup Surface**: `partykernel.parties` is queried by token-authenticated guest reservation views (`GuestBookingsController` / `GetGuestReservationViewQueryHandler`) via explicit `IRlsElevationScope` (`PreAuthLookup`).

## Global Invariants
- **Canonical Party SSoT & Cross-Module Contracts**: Peer modules (CRM, Venue, Academy, Finance) never reference `PartyKernel` projects directly; all cross-module access goes through Core contracts (`IPartyReader`, `IPartyKernelContract`, `ICrmPartyReadService`, `ICrmPartyWriteFacade`, and `PartyKernelPersonnelDirectoryReader` implementing `IPersonnelDirectorySource`).
- **Atomic Search Index Sync**: `PartyKernelDbContext.SaveChanges[Async]` synchronously updates `PartyLookupSearchTerms` for any added, modified, or deleted `Party`, `PartyPerson`, or `PartyOrganization` within the same transaction.
- **Idempotent Party Creation Receipts**: High-throughput person, organization, and contact-point provisioning records durable per-tenant receipts (`PartyPersonCreateReceipt`, `PartyOrganizationCreateReceipt`, `ContactPointCreateReceipt`) alongside Core 3-TX `ModuleIdempotencyReceipt`.

## Global Side Effects
- Persists to `"partykernel"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; maintains `PartyLookupSearchTerms` index rows on every party save; registers `/api/v1/party-kernel`; schedules `PartyKernelSoftDeleteCleanupJob`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj`

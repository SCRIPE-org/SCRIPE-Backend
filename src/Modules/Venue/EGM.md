# Venue Blueprint

## System Overview
Sovereign physical venue operations, facility resource profiling, availability/blackout/maintenance calendars, capacity-bucket conflict resolution, and booking/reservation/guest-access lifecycle module (`net10.0`).

## Subdirectories & System Boundaries
- **Venue.Domain**: [./Venue.Domain/EGM.md](./Venue.Domain/EGM.md) - Domain entities (`VenueProfile`, `Facility`, `FacilityResourceProfile`, `SchedulableResource`, `AvailabilityCalendar`, `AvailabilityWindow`, `AvailabilityException`, `Blackout`, `MaintenanceBlock`, `Reservation`, `BookingRequest`, `BookingHold`, `ResourceCapacityBucket`, `CapacityLedgerEntry`, `BookingStatusHistory`, `BookingIdempotencyRecord`, `GuestReservationAccess`), availability precedence engine (`AvailabilityPrecedenceResolver`), and conflict engine (`ConflictEvaluator`, `ResourceGraph`).
- **Venue.Application**: [./Venue.Application/EGM.md](./Venue.Application/EGM.md) - AstraFlow CQRS commands/queries, operational scope guards (`FacilityOperationalScopeGuard`, `VenueOperationalScopeGuard`), `AvailabilityProjectionResolver`, `CapacityBucketAllocator`, `CapacityTransferCoordinator`, `BookingSlotPolicyValidator`, `ResourceBlockAuthoringService`, `GuestSessionTokenService`, `SchedulableResourceReader`, and `VenueEntityTypeCatalog`.
- **Venue.Infrastructure**: [./Venue.Infrastructure/EGM.md](./Venue.Infrastructure/EGM.md) - Multi-provider `VenueDbContext` (`"venue"` schema, `CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative`, cross-provider `RowVersion` management), `VenueOperationalScopeOwnershipVerifier`, `FacilityResourceProfileReader`, `VenueSportsContract`, `VenueBookingIdempotencyReceiptPurger`, PBAC/menu/feature providers, and 3 `IAutoRegisteredJob` workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"venue"` schema via `VenueDbContext` (`SqlServerVenueDbContext`, `PostgreSqlVenueDbContext`, `OracleVenueDbContext`, 20 mapped entities across all 3 providers, 20/20 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (17, nullable `Guid? TenantId`)**: `AvailabilityCalendar` (`availability_calendars`), `AvailabilityException` (`availability_exceptions`), `AvailabilityWindow` (`availability_windows`), `Blackout` (`blackouts`), `BookingHold` (`booking_holds`), `BookingIdempotencyRecord` (`booking_idempotency_records`), `BookingRequest` (`booking_requests`), `BookingStatusHistory` (`booking_status_histories`), `CapacityLedgerEntry` (`capacity_ledger_entries`), `Facility` (`facilities`), `FacilityResourceProfile` (`facility_resource_profiles`), `GuestReservationAccess` (`guest_reservation_accesses`), `MaintenanceBlock` (`maintenance_blocks`), `Reservation` (`reservations`), `ResourceCapacityBucket` (`resource_capacity_buckets`), `SchedulableResource` (`schedulable_resources`), `VenueProfile` (`venue_profiles`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth / Guest Booking Lookup Surface**: Token-authenticated guest booking views (`GuestBookingsController` / `GetGuestReservationViewQueryHandler`) resolve `guest_reservation_accesses`, `reservations`, `schedulable_resources`, `facility_resource_profiles`, `facilities`, and `venue_profiles` before JWT tenant context exists under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Global Invariants
- **Non-Negative Capacity Ledger & Concurrency**: `VenueDbContext.ApplyCapacityBucketInvariant` enforces `CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative` (`ConsumedQuantity >= 0`) across all 3 providers; `RowVersion` is DB-owned on SQL Server and application-generated on PostgreSQL/Oracle (`UpdateRowVersions()`).
- **Facility & Venue Operational Scope**: Operational mutations/queries enforce branch/facility/venue scope via `FacilityOperationalScopeGuard`, `VenueOperationalScopeGuard`, and `VenueOperationalScopeOwnershipVerifier` (`IOperationalScopeTargetOwnershipVerifier`).
- **Zero Peer `<ProjectReference>`**: Venue integrates with SportsCore, Identity, Finance, and Contacts strictly via Core contracts (`IVenueSportsContract`, `IContactReader`, `IFacilityResourceProfileReader`, `ISchedulableResourceReader`, `IOperationalScopeTargetOwnershipVerifier`; token-authenticated guest reads touch `contacts.contacts` under `PreAuthLookup`).

## Global Side Effects
- Persists to `"venue"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; registers `/api/v1/venue-profiles`; expires stale holds (`BookingHoldExpiryJob`), reconciles quotas (`BookingQuotaReconciliationJob`), purges booking idempotency records (`VenueBookingIdempotencyReceiptPurger`), and runs `VenueSoftDeleteCleanupJob`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Venue.Domain.Tests/Venue.Domain.Tests.csproj`
- Run: `dotnet test SCRIPE-Backend/tests/Venue.Application.Tests/Venue.Application.Tests.csproj`

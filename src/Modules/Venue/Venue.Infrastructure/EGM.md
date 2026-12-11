# Venue.Infrastructure

## Overview
Multi-provider EF Core persistence (`venue` schema with cross-provider `RowVersion` and non-negative capacity check constraints), operational scope ownership verifier, booking hold expiry/quota reconciliation jobs, and PBAC/menu/feature providers (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddVenueModule(IServiceCollection, IConfiguration)` — registers `AddVenueApplication`, multi-provider `VenueDbContext` (`SqlServerVenueDbContext`, `OracleVenueDbContext`, `PostgreSqlVenueDbContext`), `AddOutboxProcessing<VenueDbContext>()`, `AddModuleReceiptContext<VenueDbContext>("Venue")`, `IVenueUnitOfWork` (`VenueUnitOfWork`), 18 repository implementations, `IFacilityResourceProfileReader` (`FacilityResourceProfileReader`), `IVenueSportsContract` (`VenueSportsContract`), `IOperationalScopeTargetOwnershipVerifier` (`VenueOperationalScopeOwnershipVerifier`), `IIdempotencyReceiptPurger` (`VenueBookingIdempotencyReceiptPurger`), `IReportDatasetProvider` (`VenueUtilizationReportDatasetProvider` / `venue.utilization`), 3 `IAutoRegisteredJob` workers (`VenueSoftDeleteCleanupJob`, `BookingHoldExpiryJob`, `BookingQuotaReconciliationJob`), `VenueModuleRegistration` (`/api/v1/venue-profiles`), `VenueModuleSeeder`, `VenueDevDataSeeder`, `VenueFeatureProvider`, `VenuePermissionProvider`, `VenueMenuProvider`
- **Persistence (`./Persistence/`)**: `VenueDbContext` (schema `"venue"`, separate `SqlServerVenueDbContext` / `PostgreSqlVenueDbContext` / `OracleVenueDbContext`, `ApplyTenantFilters`, `ApplyCapacityBucketInvariant`, `UpdateRowVersions`), `VenueUnitOfWork`, 17 entity configurations, 18 repositories, and seeders
- **Services, Reporting, Providers & Jobs (`./Services/`, `./Reporting/`, `./Providers/`, `./BackgroundJobs/`)**: `FacilityResourceProfileReader`, `VenueSportsContract`, `VenueOperationalScopeOwnershipVerifier`, `VenueBookingIdempotencyReceiptPurger`; `VenueUtilizationReportDatasetProvider`; `VenueFeatureProvider`, `VenuePermissionProvider` (split across Facilities, ResourcesAndAvailability, OperationsAndRequests, BookingLifecycle), `VenueMenuProvider`; `BookingHoldExpiryJob`, `BookingQuotaReconciliationJob`, `VenueSoftDeleteCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"venue"` schema via `VenueDbContext` (20 entities across PG/SQL/Oracle, 20/20 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (17, nullable `Guid? TenantId`)**: `availability_calendars`, `availability_exceptions`, `availability_windows`, `blackouts`, `booking_holds`, `booking_idempotency_records`, `booking_requests`, `booking_status_histories`, `capacity_ledger_entries`, `facilities`, `facility_resource_profiles`, `guest_reservation_accesses`, `maintenance_blocks`, `reservations`, `resource_capacity_buckets`, `schedulable_resources`, `venue_profiles`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth / Guest Booking Lookup**: `GuestBookingsController` / `GetGuestReservationViewQueryHandler` queries `guest_reservation_accesses`, `reservations`, `schedulable_resources`, `facility_resource_profiles`, `facilities`, and `venue_profiles` via token authentication under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Invariants
- **Provider-Parity Concurrency & Check Constraints**: On non-SQL-Server providers (PostgreSQL, Oracle), `VenueDbContext.OnModelCreating` marks every `byte[] RowVersion` as `ValueGenerated.Never` + `IsConcurrencyToken = true` and rotates it in `UpdateRowVersions()` on `SaveChanges`; `ApplyCapacityBucketInvariant` quotes `ConsumedQuantity` per provider (`[col]` vs. `"col"`) for `CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative`.
- **Dual Receipt Cleanup**: Core's `RegisteredModuleReceiptPurger` purges `venue.idempotency_receipts`, while `VenueBookingIdempotencyReceiptPurger` purges expired domain `BookingIdempotencyRecord` rows.
- **Zero Peer `<ProjectReference>`**: `Venue.Infrastructure.csproj` references only `Venue.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and booking/capacity DML in `"venue"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox events; runs `BookingHoldExpiryJob`, `BookingQuotaReconciliationJob`, and `VenueSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Venue.Application.Tests/Venue.Application.Tests.csproj`

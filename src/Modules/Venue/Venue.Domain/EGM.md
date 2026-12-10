# Venue.Domain

## Overview
Physical facility entities, scheduling/booking aggregates, availability precedence solver, resource conflict graph engine, repository interfaces, and specifications for Venue (`net10.0`).

## Interface
- **Entities (`./Entities/`)**:
  - *Facilities & Venues*: `VenueProfile`, `Facility`, `FacilityResourceProfile`, `FacilityModel`, `FacilityResourceUsageType`, `Court`, `CourtCluster`, `OperatingPolicy`, `OperatingDays`, `PublicationStatus`
  - *Scheduling & Availability*: `SchedulableResource`, `AvailabilityCalendar`, `AvailabilityCalendarStatus`, `AvailabilityWindow`, `AvailabilityException`, `AvailabilityExceptionMode`, `AvailabilityExceptionSource`, `Blackout`, `MaintenanceBlock`
  - *Booking & Capacity*: `Reservation` (`Reservation.CommercialSettlement.cs`), `ReservationLifecycle`, `BookingRequest`, `BookingHold`, `BookingHoldStatus`, `BookingSlotPolicy`, `CapacityPolicy`, `ResourceCapacityBucket`, `CapacityLedgerEntry`, `CapacityLedgerEntryReason`, `BookingStatusHistory`, `BookingIdempotencyRecord`, `GuestReservationAccess`, `IHasRowVersion`
- **Availability Engine (`./Availability/`)**: `AvailabilityPrecedenceResolver`, `AvailabilityWindowMatcher`, `AvailabilityDecision`, `AvailabilityResolution`, `AvailabilitySourceLayer`
- **Conflict Engine (`./ConflictEngine/`)**: `ConflictEvaluator`, `ResourceGraph`, `AllocationRequest`, `ActiveAllocation`, `AvailabilityProjection`, `ConflictEvaluation`, `ConflictReasonCode`, `ResourceBucketKey`
- **Interfaces & Specifications (`./Interfaces/`, `./Specifications/`)**: 18 repository interfaces (`IVenueProfileRepository`, `IFacilityRepository`, `IFacilityResourceProfileRepository`, `ISchedulableResourceRepository`, `IAvailabilityCalendarRepository`, `IReservationRepository`, `IBookingHoldRepository`, `IResourceCapacityBucketRepository`, `ICapacityLedgerEntryRepository`, `IBookingIdempotencyRecordRepository`, `IGuestReservationAccessRepository`, `IVenueAttentionRepository`, etc.) and 4 search specifications

## Invariants
- **Deterministic Availability Precedence**: `AvailabilityPrecedenceResolver` evaluates calendar layers (`AvailabilitySourceLayer`) consistently across operating windows, exceptions, blackouts, and maintenance blocks before allowing capacity consumption.
- **Hierarchical Resource Conflict Safety**: `ConflictEvaluator` and `ResourceGraph` prevent double-booking across parent/child or cluster-linked schedulable resources (`ResourceBucketKey`).
- **Optimistic Concurrency Contract**: Aggregate roots implementing `IHasRowVersion` require concurrent bucket/reservation mutations to validate `RowVersion` across all database providers.
- **Zero Peer Dependencies**: `Venue.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, engines, and contracts persisted by `VenueDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Venue.Domain.Tests/Venue.Domain.Tests.csproj`

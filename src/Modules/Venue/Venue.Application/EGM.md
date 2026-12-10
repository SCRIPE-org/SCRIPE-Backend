# Venue.Application

## Overview
AstraFlow CQRS commands and queries for facility authoring, availability calendars, resource blocks, booking holds/reservations, capacity allocation/transfers, guest access sessions, and operational scope guards (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddVenueApplication` — registers `VenueEntityTypeCatalog`, `FacilityOperationsEntityExistenceChecker`, `ResourceSchedulingBookingEntityExistenceChecker`, `FacilityOperationalScopeGuard`, `VenueOperationalScopeGuard`, `AvailabilityProjectionResolver` (`IAvailabilityProjectionResolver` & `IAvailabilityDecisionResolver`), `ICapacityBucketAllocator` (`CapacityBucketAllocator`), `ICapacityTransferCoordinator` (`CapacityTransferCoordinator`), `ResourceBlockAuthoringService`, `ISchedulableResourceReader` (`SchedulableResourceReader`), `IBookingSlotPolicyValidator` (`BookingSlotPolicyValidator`), and `GuestSessionTokenService`
- **Abstractions & Contracts (`./Abstractions/`, `./Contracts/`)**: `IVenueUnitOfWork`, `IAvailabilityProjectionResolver`, `IAvailabilityDecisionResolver`, `ICapacityBucketAllocator`, `ICapacityTransferCoordinator`, `IBookingSlotPolicyValidator`, `CapacityAllocationOutcome`, `CapacityTransferOutcome`, `IVenueSportsContract`
- **Authorization (`./Authorization/`)**: `FacilityOperationalScopeGuard`, `VenueOperationalScopeGuard`
- **Commands & Queries (`./Commands/`, `./Queries/`)**: 120 command/handler/validator files covering venue profiles, facilities, resource profiles, schedulable resources, availability calendars/exceptions, blackouts, maintenance blocks, booking drafts/holds/capability-aware confirmations/external settlement confirmation/check-in/completion/cancellation/resource transfers, and guest booking links; 69 query files including availability search, operations calendar, attention signals, and guest reservation views
- **Services, Validation & Mapping (`./Services/`, `./Validation/`, `./Validators/`, `./Mapping/`)**: `CapacityBucketAllocator`, `CapacityTransferCoordinator`, `ConflictRejectionMapper`, `BookingIdempotencyRecordMapper`, `GuestFinancialSummaryResolver`, `ResourceBlockAuthoringService`, `GuestSessionTokenService`, `AvailabilityCalendarValidation`, `FacilityResourceProfileValidation`, and 40 compile-time `*Maps.cs`/`*Projection.cs` files

## Invariants
- **Atomic Capacity Allocation & Transfer**: Reservations and holds consume/release capacity exclusively through `CapacityBucketAllocator` and `CapacityTransferCoordinator`, enforcing `BookingSlotPolicyValidator` and mapping conflicts via `ConflictRejectionMapper`.
- **Two-Layer Operational Scope Enforcement**: Facility and scheduling operations verify caller branch/facility/venue grants through `FacilityOperationalScopeGuard` and `VenueOperationalScopeGuard`.
- **Guest Access Token Discipline**: Public guest reservation links are validated and exchanged through `GuestSessionTokenService` with dedicated validators (`GenerateGuestAccessCommandValidator`, `ExchangeGuestSessionCommandValidator`, `RevokeGuestAccessCommandValidator`, `CancelGuestReservationCommandValidator`).
- **Zero Peer Dependencies**: `Venue.Application.csproj` references only `Venue.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Executes capacity ledger mutations and booking lifecycle transitions via `IVenueUnitOfWork` and writes durable `BookingIdempotencyRecord` entries alongside Core 3-TX receipts.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Venue.Application.Tests/Venue.Application.Tests.csproj`

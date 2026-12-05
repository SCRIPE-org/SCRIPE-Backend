# OrganizationCore.Application Blueprint

## System Overview
AstraFlow CQRS handlers, validators, and read-contract services for Legal Entities, Business Units, Branches, Sites, Departments, and Teams.

## Application Contracts & Flows
- Implements `Create*/Update*/Delete*` and `SetDepartmentStatusCommandHandler` with `IIdempotentCommand` and `IRequireFeature`.
- Implements `IBranchReader` (exposing `BranchSummary.TimeZone` for attendance/holiday localization) and `IDepartmentReader` (including batched `GetByIdsAsync` to eliminate N+1 queries across HRMS directory and overview endpoints).
- Uses `Core.Application/Validation/CompositionCycleGuard` to prevent self-referencing or cyclic parent department hierarchies.

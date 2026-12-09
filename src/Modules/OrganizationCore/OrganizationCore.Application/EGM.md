# OrganizationCore.Application Blueprint

## System Overview
AstraFlow CQRS handlers, validators, and read-contract services for Legal Entities, Business Units, Branches, Sites, Departments, and Teams.

## Application Contracts & Flows
- Implements `Create*/Update*/Delete*` and `SetDepartmentStatusCommandHandler` with `IIdempotentCommand` and `IRequireFeature`.
- Implements `IBranchReader` (exposing `BranchSummary.TimeZone` for attendance/holiday localization), `ISiteReader` (exposing optional `SiteSummary.BranchId`), and `IDepartmentReader` (including batched `GetByIdsAsync` to eliminate N+1 queries across HRMS directory and overview endpoints).
- Enforces fail-closed tenant ownership and `IOperationalScopeAccessResolver` branch scope (`OrganizationBranchScopeHelper`) across `OrganizationCore` commands/queries, `OrganizationCoreEntityExistenceChecker` (all 6 keys single + batch), `OrganizationBranchLookupProvider`, and `OrganizationTeamLookupProvider`.
- Uses `Core.Application/Validation/CompositionCycleGuard` to prevent self-referencing or cyclic parent department hierarchies.

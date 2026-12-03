# Hrms.Application Blueprint

## System Overview
AstraFlow CQRS command, query, validation, and DTO layer orchestrating HRMS business workflows cleanly over `Hrms.Domain` abstractions and `Core.Application` contracts.

## Application Contracts & Flows
- **CQRS & Validation**: Commands (`ICommand<T>`) and queries (`IQuery<Result<T>>`) backed by FluentValidation validators across StaffMember, EmploymentContracts, Compensation, Attendance, Schedules, Leaves, Payroll, Recruitment, Overview, and Reports.
- **Idempotency & Feature Entitlements**: Mutating commands implement `IIdempotentCommand` with `IdempotencyContext.ResolveAmbientKey(IdempotencyKey)` and `IRequireFeature` gated on `"Hrms.Enabled"`.
- **Cross-Module Integration**: Uses `IBranchReader` (including `BranchSummary.TimeZone`), batched `IDepartmentReader.GetByIdsAsync`, `INotificationService` for bilingual EN/AR leave approval and rejection notifications, and `CompositionCycleGuard` for DAG/cycle validation.

## Global Invariants
- Zero direct `MediatR`, `AutoMapper`, or `Infrastructure` dependencies; zero N+1 loops over `IDepartmentReader` or `IBranchReader`.
- Payroll finalization and leave settlement handlers preserve strict non-monetary/statutory calculation invariants without raw HTTP/controller leaks.

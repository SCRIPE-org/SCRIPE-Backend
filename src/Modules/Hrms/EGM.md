# HRMS Module Blueprint

## System Overview
Sovereign human resources and payroll operations module (`net10.0`) managing staff lifecycle, employment contracts, compensation components, shift templates, work schedules, attendance capture/corrections/overtime/absence confirmation, leave types/balances/holidays/requests/carryover/settlements, payroll periods/runs/statutory deductions/finalization, recruitment pipeline, certifications, qualifications, competencies, assignments, availability, and operational reporting.

## Subdirectories & System Boundaries
- **Hrms.Domain**: [./Hrms.Domain/EGM.md](./Hrms.Domain/EGM.md) - Entities (`StaffMember`, `EmploymentContract`, `AttendanceRecord`, `LeaveRequest`, `LeaveBalance`, `PayrollRun`, `PayrollPeriod`, `Candidate`, `ShiftTemplate`, `WorkSchedule`, etc.), enums, and repository interfaces.
- **Hrms.Application**: [./Hrms.Application/EGM.md](./Hrms.Application/EGM.md) - AstraFlow CQRS commands/queries (`ICommand<T>`, `IQuery<Result<T>>`), FluentValidation validators, `IRequireFeature` + `IIdempotentCommand` contracts, and batched `IDepartmentReader.GetByIdsAsync` integration.
- **Hrms.Infrastructure**: [./Hrms.Infrastructure/EGM.md](./Hrms.Infrastructure/EGM.md) - Multi-provider `HrmsDbContext` (`"hrms"` schema), `SqlServer` / `PostgreSql` / `Oracle` `ProviderDbContexts`, `HrmsModuleSeeder`, `HrmsDevDataSeeder`, and transactional idempotency receipt persistence.

## Global Invariants
- **Core-Only Cross-Module Contracts**: Communicates with OrganizationCore, Identity, Media, and Finance exclusively via `Core.Application` contracts (`IBranchReader`, `IDepartmentReader`, `INotificationService`, `IIdEncryptionService`, `IOperationalScopeAccessResolver`, `IRestrictedFieldsResolver`), plus `Core.Domain/Utilities/EgyptPhoneAndNationalIdValidator` and `Core.Application/Validation/CompositionCycleGuard`. Zero peer `<ProjectReference>` links.
- **Fail-Closed Multi-Tenant & Field-Level Security**: Enforces PBAC `[PermissionRequired]`, `IRequireFeature`, branch/tenant query filters, encrypted wire GUIDs (`EncryptedGuidModelBinder` with `AllowLegacyPlaintextStringFallback = false`), `[AuditRedacted]` on sensitive compensation/personal fields, and `CsvFormulaGuard.Neutralize` on exports.
- **Deterministic Sequences & 3-TX Idempotency**: Staff codes use `EMP-{000000}` atomic database sequences with `EnsureEmployeeSequenceFloorsAsync`; mutating commands enforce `IdempotencyContext.ResolveAmbientKey`.

## Global Side Effects
- Persists to `"hrms"` schema tables across SQL Server, PostgreSQL, and Oracle; emits leave decision bilingual notifications via `INotificationService`; registers `/api/v1/hrms/*` REST controllers and workspace `"hrms"`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Hrms.Application.Tests/Hrms.Application.Tests.csproj`

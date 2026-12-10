# HRMS Module Blueprint

## System Overview
Sovereign human resources and payroll operations module (`net10.0`) managing staff lifecycle, employment contracts, compensation components, shift templates, work schedules, attendance capture/corrections/overtime/absence confirmation, leave types/balances/holidays/requests/carryover/settlements, payroll periods/runs/statutory deductions/finalization, recruitment pipeline, certifications, qualifications, competencies, assignments, availability, and operational reporting.

## Subdirectories & System Boundaries
- **Hrms.Domain**: [./Hrms.Domain/EGM.md](./Hrms.Domain/EGM.md) - Entities (`StaffMember`, `EmploymentContract`, `AttendanceRecord`, `LeaveRequest`, `LeaveBalance`, `PayrollRun`, `PayrollPeriod`, `Candidate`, `ShiftTemplate`, `WorkSchedule`, etc.), enums, and repository interfaces.
- **Hrms.Application**: [./Hrms.Application/EGM.md](./Hrms.Application/EGM.md) - AstraFlow CQRS commands/queries (`ICommand<T>`, `IQuery<Result<T>>`), FluentValidation validators, `IRequireFeature` + `IIdempotentCommand` contracts, and batched `IDepartmentReader.GetByIdsAsync` integration.
- **Hrms.Infrastructure**: [./Hrms.Infrastructure/EGM.md](./Hrms.Infrastructure/EGM.md) - Multi-provider `HrmsDbContext` (`"hrms"` schema), `SqlServer` / `PostgreSql` / `Oracle` `ProviderDbContexts`, `HrmsModuleSeeder`, `HrmsDevDataSeeder`, and transactional idempotency receipt persistence.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"hrms"` schema via `HrmsDbContext` (`SqlServerHrmsDbContext`, `PostgreSqlHrmsDbContext`, `OracleHrmsDbContext`, 38 mapped entities across all 3 providers, 38/38 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (35, nullable `Guid? TenantId`)**: All 35 HRMS domain tables (`attendance_records`, `attendance_record_corrections`, `candidates`, `candidate_activities`, `candidate_documents`, `candidate_interviews`, `certifications`, `compensation_components`, `compensation_records`, `employment_contracts`, `employment_lifecycle_changes`, `employment_records`, `job_definitions`, `job_grades`, `leave_balances`, `leave_balance_movements`, `leave_requests`, `leave_types`, `payroll_employee_results`, `payroll_line_items`, `payroll_periods`, `payroll_runs`, `public_holidays`, `qualifications`, `shift_templates`, `staff_assignments`, `staff_availabilities`, `staff_competencies`, `staff_documents`, `staff_members`, `staff_personal_records`, `staff_schedule_assignments`, `staff_shift_assignments`, `work_schedules`, `work_schedule_days`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).

## Global Invariants
- **Core-Only Cross-Module Contracts**: Communicates with OrganizationCore, Identity, Media, and Finance exclusively via `Core.Application` contracts (`IBranchReader`, `IDepartmentReader`, `IStaffReader`, `INotificationService`, `IIdEncryptionService`, `IOperationalScopeAccessResolver`, `IRestrictedFieldsResolver`), plus `HrmsPersonnelDirectoryReader` (`IPersonnelDirectorySource`, `PersonnelSource.Hrms`), `Core.Domain/Utilities/EgyptPhoneAndNationalIdValidator`, and `Core.Application/Validation/CompositionCycleGuard`. Zero peer `<ProjectReference>` links.
- **Fail-Closed Multi-Tenant, Reporting Hierarchy & Field-Level Security**: Enforces PBAC `[PermissionRequired]`, `IRequireFeature`, branch/department operational scope expansion + `DirectReports` / `ReportingTree` traversal via `IStaffReader`, encrypted wire GUIDs (`EncryptedGuidModelBinder` with `AllowLegacyPlaintextStringFallback = false`), `[AuditRedacted]` on sensitive compensation/personal fields, and `CsvFormulaGuard.Neutralize` on exports.
- **Deterministic Sequences & 3-TX Idempotency**: Staff codes use `EMP-{000000}` atomic database sequences with `EnsureEmployeeSequenceFloorsAsync`; mutating commands enforce `IdempotencyContext.ResolveAmbientKey`.

## Global Side Effects
- Persists to `"hrms"` schema tables across SQL Server, PostgreSQL, and Oracle; emits leave decision bilingual notifications via `INotificationService`; registers `/api/v1/hrms/*` REST controllers and workspace `"hrms"`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Hrms.Application.Tests/Hrms.Application.Tests.csproj`

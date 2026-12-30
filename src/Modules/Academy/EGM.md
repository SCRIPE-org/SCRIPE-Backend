# Academy Blueprint

## System Overview
Sovereign sports academy operations module (`net10.0`) covering seasons, programs, offerings, external locations, athlete intake & public QR passes, skill trials, enrollments, training groups, sessions, attendance, operational metrics/exports, and Finance receivables projection.

## Subdirectories & System Boundaries
- **Academy.Domain**: [./Academy.Domain/EGM.md](./Academy.Domain/EGM.md) - Domain entities (`AcademyAthlete`, `AcademyTrial`, `AcademyEnrollment`, `TrainingGroup`, `TrainingSession`, `SessionAttendance`, etc.), lifecycle enums, `AcademyAgePolicy`, `GroupCapacityPolicy`, and `TrialRubricPolicy`.
- **Academy.Application**: [./Academy.Application/EGM.md](./Academy.Application/EGM.md) - AstraFlow CQRS commands/queries, `YouthSafeguardingPolicy` + `AcademyYouthSafeguardingFieldEvaluator`, `SessionAttendanceService`, `TrainingSessionService`, `SessionAccessPolicy`, `AttendanceAccessPolicy`, and `ExportAcademyOperationalReportQueryHandler` / `ExportAcademyFeesReceivablesQueryHandler`.
- **Academy.Infrastructure**: [./Academy.Infrastructure/EGM.md](./Academy.Infrastructure/EGM.md) - Multi-provider `AcademyDbContext` (`"academy"` schema), `AcademyAssignmentScopeGuard`, `AthleteNumberGenerator` (via Core `ISequenceGenerator`), 3-TX receipt registration (`AddModuleReceiptContext<AcademyDbContext>("Academy")`), bounded keyset `DataExchange` providers, `IReportDatasetProvider` reporting (`academy.operational`, `academy.fees-receivable`), `AcademyPermissionProvider`, `AcademyMenuProvider`, and `IAutoRegisteredJob` workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"academy"` schema via `AcademyDbContext` (`SqlServerAcademyDbContext`, `OracleAcademyDbContext`, `PostgreSqlAcademyDbContext`, 20 mapped entities across all 3 providers, 20/20 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (6, non-nullable `Guid TenantId`)**: `AthleteNumberSequence` (`AthleteNumberSequences`), `AttendanceCorrection` (`AttendanceCorrections`), `SessionAttendance` (`SessionAttendance`), `TrainingSession` (`TrainingSessions`), `TrainingSessionCoach` (`TrainingSessionCoaches`), `TrainingSessionSchedulingFence` (`TrainingSessionSchedulingFences`).
- **`HybridStrict` (11, nullable `Guid? TenantId`)**: `AcademyAthlete` (`Athletes`), `AcademyEnrollment` (`Enrollments`), `AcademyProgram` (`Programs`), `AcademySeason` (`Seasons`), `AcademyTenantSport` (`TenantSports`), `AcademyTrial` (`Trials`), `ExternalLocation` (`ExternalLocations`), `GroupMembership` (`GroupMemberships`), `ProgramOffering` (`Offerings`), `TrainingGroup` (`TrainingGroups`), `TrainingGroupCoach` (`GroupCoaches`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth Public Lookup Surface**: Public athlete QR pass views (`AcademyAthletesController`) read `academy.Athletes` under scoped `RlsElevationReason.PreAuthLookup`.

## Global Invariants
- **Zero Peer `<ProjectReference>`**: Academy integrates with SportsCore, CatalogPricing, Finance, HRMS, Contacts, and Identity solely through Core contracts (`ISportsCoreContract`, `IContactsContract`, `ICatalogPricingContract?`, `IFinanceContract?`, `ICommercialCapabilityResolver?`, `IPersonnelDirectoryReader`, `IOperationalScopeAccessResolver`, `INotificationService`).
- **Youth Safeguarding & Branch/Assignment Isolation**: Minor PII is stripped fail-closed by `YouthSafeguardingPolicy` and `AcademyYouthSafeguardingFieldEvaluator`; operational reads/writes enforce tenant scope, branch scope (`IOperationalScopeAccessResolver`), and coach assignment scope (`AcademyAssignmentScopeGuard`).
- **Finance SSoT & Safe Exports**: Enrollments support `CommercialSettlementMode` (`FreeNonCommercial`, `NativeFinance`, `ExternalSettlement`), explicit external settlement confirmation, and optional native Finance reconciliation (`IFinanceContract?` with `"academy-enrollment:{Id:N}"`); CSV exports use `IIdEncryptionService`, `IRestrictedFieldsResolver`, and `CsvFormulaGuard`.

## Global Side Effects
- Persists to `"academy"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; emits `SessionLifecycleNotificationService` notifications; schedules `AcademySoftDeleteCleanupJob` and `SessionStartReminderJob`; registers `/api/v1/academy` and workspace `"academy"`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Academy.Application.Tests/Academy.Application.Tests.csproj`

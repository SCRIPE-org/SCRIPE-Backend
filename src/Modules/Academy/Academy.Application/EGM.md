# Academy.Application

## Overview
AstraFlow CQRS commands, queries, safeguarding policies, branch/assignment authorization policies, and operational services for the Academy module (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddAcademyApplication` (registers `AcademyYouthSafeguardingFieldEvaluator` as `IContextualFieldRestrictionEvaluator`, `AddAcademySearchAndDataExchange`, `TrainingSessionService`, `SessionAttendanceService`)
- **Abstractions (`./Abstractions/`)**: `IAcademyRepository<T>`, `IAcademyUnitOfWork`, `IAthleteNumberGenerator`, `ITrainingSessionStore`, `ISessionAttendanceStore`, `ISessionLifecycleNotificationService`, `IAcademyOperationalReportDatasetBuilder`, `IAcademyFeesReceivableReportDatasetBuilder`
- **Commands & Queries (`./Commands/`, `./Queries/`)**: Handlers for athletes (`AthleteCommands.cs`, `AthleteQueries.cs`), trials (`TrialCommands.cs`, `TrialQueries.cs`), enrollments (`EnrollmentCommands.cs`, `ConfirmEnrollmentExternalSettlementCommand.cs`, `EnrollmentQueries.cs`), groups (`GroupCommands.cs`, `GroupQueries.cs`), sessions (`SessionCommands.cs`, `SessionQueries.cs`), attendance (`AttendanceCommands.cs`, `AttendanceQueries.cs`), programs/offerings/seasons/locations/sports, overview (`GetAcademyOverviewQueryHandler`), analytics (`GetAcademyOperationalMetricsQueryHandler`), operational report export (`ExportAcademyOperationalReportQueryHandler`), and receivables (`GetAcademyFeesReceivablesQueryHandler`, `ExportAcademyFeesReceivablesQueryHandler`)
- **Security & Safeguarding (`./Security/`, `./Policies/`)**: `AcademyYouthSafeguardingFieldEvaluator`, `YouthSafeguardingPolicy` (`SanitizeForUserAsync`, `GetRestrictedFieldsForContext`, `HasGuardianPhoneAuthority`), `IAcademyAssignmentScopeGuard`, `SessionAccessPolicy`, `AttendanceAccessPolicy`, `AcademyRoleTemplateCatalog`
- **Services (`./Services/`)**: `EnrollmentCommercialHelper`, `SessionAttendanceService` (`ListAsync`, `GetAsync`, `RecordAsync` capped at `MaxBulkSize = 200`, `CorrectAsync`, `HistoryAsync`), `TrainingSessionService`, `TrainingSessionTime`, `WeeklyScheduleFormatter`

## Invariants
- **Feature & Cross-Module Contracts**: Commands/queries gate on `IRequireFeature` (`Academy.Enabled`) and communicate with peer modules strictly via Core interfaces (`ISportsCoreContract`, optional `IFinanceContract?` & `ICatalogPricingContract?` & `ICommercialCapabilityResolver?`, `IPersonnelDirectoryReader`, `IOperationalScopeAccessResolver`, `INotificationService`).
- **Fail-Closed Safeguarding**: `YouthSafeguardingPolicy` strips `NationalId`, `MedicalNotes`, `GuardianPhone`, `GuardianName`, `EmergencyContactName`, and `EmergencyContactPhone` by default unless purpose-bound permissions and context hold; platform override requires `IAuditService.LogSecurityEventAsync("ACADEMY_SAFEGUARDING_PLATFORM_OVERRIDE", ...)`.
- **Two-Gate Attendance & Session Authorization**: `SessionAttendanceService` and `SessionAccessPolicy` / `AttendanceAccessPolicy` enforce BOTH branch scope (`IOperationalScopeAccessResolver.GetAccessibleBranchIdsAsync` / `CanAccessBranchAsync` with `"branches.scope-override"`) AND coach assignment scope (`IAcademyAssignmentScopeGuard` / omitted `PermissionScopes`).
- **Finance SSoT & CWE-1236 Export Safety**: `GetAcademyFeesReceivablesQueryHandler` reads projections exclusively from `IFinanceContract` (reconciling `Issued` invoices alongside canonical `Invoiced` billing status); `ExportAcademyOperationalReportQueryHandler` and `ExportAcademyFeesReceivablesQueryHandler` delegate dataset construction to `AcademyOperationalReportDatasetProvider` / `AcademyFeesReceivableReportDatasetProvider` (enforcing encrypted external IDs via `IIdEncryptionService`, FLS redaction via `IRestrictedFieldsResolver`, and formula-injection neutralization via `CsvFormulaGuard`) and rendering to `IDocumentGenerationService`.

## Side Effects
- Executes command transactions via `IAcademyUnitOfWork`, emits `ISessionLifecycleNotificationService` notifications, allocates athlete sequences via `IAthleteNumberGenerator`, and writes security audit logs on safeguarding overrides.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Academy.Application.Tests/Academy.Application.Tests.csproj`

# Finance.Infrastructure

## Overview
Multi-provider EF Core persistence (`finance` schema), `IFinanceContract` and `IFinanceReservationSummaryReader` cross-module services, analytics repository, 3-TX idempotency receipts, soft-delete cleanup worker, seeders, and PBAC/menu/feature providers.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddFinanceModule(IServiceCollection, IConfiguration)` — registers `AddFinanceApplication`, multi-provider `FinanceDbContext` (`SqlServerFinanceDbContext`, `OracleFinanceDbContext`, `PostgreSqlFinanceDbContext`), `AddOutboxProcessing<FinanceDbContext>()`, `AddModuleReceiptContext<FinanceDbContext>("Finance")`, `IFinanceUnitOfWork`, 9 domain repositories + `IFinanceAnalyticsRepository`, `IFinanceReservationSummaryReader` -> `FinanceReservationSummaryReader`, `IFinanceContract` -> `FinanceContract`, `FinanceSoftDeleteCleanupJob` (`IAutoRegisteredJob`), `FinanceModuleRegistration` (`/api/v1/finance`), seeders (`FinanceModuleSeeder`, `FinanceDevDataSeeder`), and providers (`FinanceFeatureProvider`, `FinancePermissionProvider`, `FinanceMenuProvider` contributing sovereign `"finance"` workspace at `/finance`)
- **Persistence (`./Persistence/`)**: `FinanceDbContext` (`ModuleName = "Finance"`, `Schema = "finance"`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `FinanceUnitOfWork`, repositories (SQL-pushed `FinanceRepositoryScopeExtensions` conjunctive & consolidated-line scoping, `CustomerInvoiceRepository` soft-delete guards, `FinanceAnalyticsRepository` filtered `PaymentRefunds` + consolidated line aggregation), entity configurations, seeders
- **Cross-Module Services (`./Services/`)**: `FinanceContract` (`IFinanceContract`, `Finance.Enabled`-gated with `"academy.enrollment"` canonical provenance), `FinanceReservationSummaryReader` (`IFinanceReservationSummaryReader`)
- **Background Jobs (`./BackgroundJobs/`)**: `FinanceSoftDeleteCleanupJob`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`finance` schema, `FinanceDbContext`, 12 mapped entities total, 10/12 DB-RLS protected pending `PaymentAllocationLine` and `PaymentRefundLine` policy registration)**:
  - **`HybridStrict` (9, nullable `Guid? TenantId`)**: `CustomerInvoice` (`customer_invoices`), `CustomerInvoiceLine` (`customer_invoice_lines`), `CustomerInvoiceAdjustment` (`customer_invoice_adjustments`), `RecordedPayment` (`recorded_payments`), `PaymentAllocation` (`payment_allocations`), `PaymentAllocationLine` (`payment_allocation_lines`), `PaymentReceipt` (`payment_receipts`), `PaymentRefund` (`payment_refunds`), `PaymentRefundLine` (`payment_refund_lines`) — DB-RLS enforces `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
  - **Pre-Auth Lookup Surface**: `finance.customer_invoices` and `finance.recorded_payments` are read during token-authenticated guest booking lookups (`GuestBookingsController` / `GetGuestReservationViewQueryHandler` via `FinanceReservationSummaryReader`) under scoped `RlsElevationReason.PreAuthLookup`.
- **Durable 3-TX Receipts & Multi-DB Parity**: Registers `AddModuleReceiptContext<FinanceDbContext>("Finance")` and maintains synchronized SQL Server, PostgreSQL, and Oracle migrations.
- **Zero Peer `<ProjectReference>`**: References only `Finance.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and receivables ledger mutations in `"finance"` across SQL Server, PostgreSQL, and Oracle; exposes receivables summaries to Academy and Venue via `FinanceContract` and `FinanceReservationSummaryReader`; purges soft-deleted rows via `FinanceSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`

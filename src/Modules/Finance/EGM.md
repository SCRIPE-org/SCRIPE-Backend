# Finance Blueprint

## System Overview
Sovereign customer receivables, invoicing, payment allocation, receipting, and refund module (`net10.0`) acting as the single source of truth for commercial receivables across Venue and Academy via `IFinanceContract` and `IFinanceReservationSummaryReader`.

## Subdirectories & System Boundaries
- **Finance.Domain**: [./Finance.Domain/EGM.md](./Finance.Domain/EGM.md) - 9 receivables entities (`CustomerInvoice`, `CustomerInvoiceLine`, `CustomerInvoiceAdjustment`, `RecordedPayment`, `PaymentAllocation`, `PaymentAllocationLine`, `PaymentReceipt`, `PaymentRefund`, `PaymentRefundLine`), lifecycle enums, and 9 repository interfaces.
- **Finance.Application**: [./Finance.Application/EGM.md](./Finance.Application/EGM.md) - AstraFlow CQRS invoicing/payment/analytics commands and queries, `FinanceEntityTypeCatalog`, `FinanceOperationalScopeGuard`, and domain event handlers (`MaterializeReservationReceivableHandler`, `ApplyReservationCommercialAdjustmentHandler`).
- **Finance.Infrastructure**: [./Finance.Infrastructure/EGM.md](./Finance.Infrastructure/EGM.md) - Multi-provider `FinanceDbContext` (`"finance"` schema), `FinanceContract` (`IFinanceContract`), `FinanceReservationSummaryReader` (`IFinanceReservationSummaryReader`), `FinanceAnalyticsRepository`, 3-TX receipts (`AddModuleReceiptContext<FinanceDbContext>("Finance")`), `FinanceSoftDeleteCleanupJob`, seeders, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"finance"` schema via `FinanceDbContext` (`SqlServerFinanceDbContext`, `OracleFinanceDbContext`, `PostgreSqlFinanceDbContext`) with `ApplyTenantFilters(modelBuilder)` (10 mapped entities total, 10/10 RLS-protected).
  - **`HybridStrict` (9, nullable `Guid? TenantId`)**: `CustomerInvoice` (`customer_invoices`), `CustomerInvoiceLine` (`customer_invoice_lines`), `CustomerInvoiceAdjustment` (`customer_invoice_adjustments`), `RecordedPayment` (`recorded_payments`), `PaymentAllocation` (`payment_allocations`), `PaymentAllocationLine` (`payment_allocation_lines`), `PaymentReceipt` (`payment_receipts`), `PaymentRefund` (`payment_refunds`), `PaymentRefundLine` (`payment_refund_lines`) — handlers enforce non-null `TenantId`; DB-RLS enforces strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
  - **Pre-Auth Lookup Surface**: `finance.customer_invoices` and `finance.recorded_payments` are queried for token-authenticated guest booking views (`GuestBookingsController` / `GetGuestReservationViewQueryHandler` via `IFinanceReservationSummaryReader`) under scoped `RlsElevationReason.PreAuthLookup`.
- **Receivables Single Source of Truth**: Downstream modules (Academy, Venue) never duplicate ledger balances; they read/project receivables strictly through `Core.Application.Abstractions.IFinanceContract` and `IFinanceReservationSummaryReader`.
- **Zero Peer `<ProjectReference>`**: Integrates with CatalogPricing, Venue, and Academy strictly through Core contracts (`IPriceSnapshotFinanceReader`, `IFinanceContract`, `IFinanceReservationSummaryReader`, reservation integration events).

## Global Side Effects
- Persists customer invoices, adjustments, payments, allocations, receipts, refunds, and transactional outbox rows in `"finance"` across SQL Server, PostgreSQL, and Oracle; materializes receivables on reservation events; schedules `FinanceSoftDeleteCleanupJob`; registers `/api/v1/finance`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Finance.Application.Tests/Finance.Application.Tests.csproj`

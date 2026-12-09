# Finance.Application

## Overview
AstraFlow CQRS commands/queries, FluentValidation validators, operational branch-scope guard, and reservation-driven receivable event handlers for Finance (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddFinanceApplication` (registers `FinanceOperationalScopeGuard`, `FinanceEntityTypeCatalog` as `IEntityTypeCatalog`, and `FinanceEntityExistenceChecker` as `IEntityExistenceChecker`), `GetAssembly()`
- **Entity Catalog (`./FinanceEntityTypeCatalog.cs`) & Existence (`./Services/FinanceEntityExistenceChecker.cs`)**: Registers `finance.customer-invoice`, `finance.recorded-payment`, `finance.payment-receipt`, and `finance.payment-refund` in `IEntityTypeRegistry` and verifies tenant/soft-delete/scope existence
- **Abstractions (`./Abstractions/`)**: `IFinanceUnitOfWork`, `IFinanceAnalyticsRepository`
- **Authorization (`./Authorization/`)**: `FinanceOperationalScopeGuard` (partial helpers/batch resolver enforcing conjunctive `BranchId`/`SiteId`/`DepartmentId`/`FacilityResourceProfileId`/`SchedulableResourceId` scope with fail-closed unscoped gating)
- **Commands & Validators (`./Commands/`)**: `FinanceCommands.cs`, split single-purpose handlers (`IssueCustomerInvoiceCommandHandler`, `RecordExternalPaymentCommandHandler`, `AllocatePaymentCommandHandler`, `IssuePaymentReceiptCommandHandler`, `RefundPaymentCommandHandler`), shared line/scope helpers (`FinanceHandlerSupport`, `FinanceLineSettlementHelper`, `FinanceLineRefundPlanner`), `IssueCustomerInvoiceCommandValidator`, `RecordExternalPaymentCommandValidator`, `AllocatePaymentCommandValidator`, `IssuePaymentReceiptCommandValidator`, `RefundPaymentCommandValidator`
- **Queries (`./Queries/`)**: `FinanceQueries.cs`, `FinanceQueryHandlers.cs`, `FinancePaymentQueryHandlers.cs`, `GetRecordedPaymentTimelineQueryHandler.cs`, `FinanceQuerySupport.cs`, `FinanceQueryMapper.cs`, `FinanceAnalyticsQueries.cs`, `FinanceAnalyticsQueryHandlers.cs`, `FinanceAnalyticsBreakdownHandlers.cs`
- **Event Handlers (`./EventHandlers/`)**: `MaterializeReservationReceivableHandler` (gated on `Finance.Enabled` & `CommercialSettlementMode.NativeFinance`), `ApplyReservationCommercialAdjustmentHandler` (gated on `Finance.Enabled`)
- **DTOs (`./DTOs/`)**: `FinanceDtos.cs`, `FinanceDtos.Responses.cs`, `FinanceAnalyticsDtos.cs`

## Invariants
- **Feature, Provenance & Operational Scope Enforcement**: Commands and queries gate on `Finance.Enabled` (and `Finance.OnlineGateways.Enabled` where applicable), validate optional `SourceEntityTypeKey` against `IEntityTypeRegistry`, enforce conjunctive operational scope via `FinanceOperationalScopeGuard` (including line-level authorization on `AllocatePayment`/`RefundPayment` and single-rollup redaction of unauthorized lines on consolidated invoices), and fail closed on unscoped records without tenant-wide scope.
- **Event-Driven Receivable Materialization**: `MaterializeReservationReceivableHandler` and `ApplyReservationCommercialAdjustmentHandler` project reservation lifecycle/commercial adjustments into `CustomerInvoice` / `CustomerInvoiceAdjustment` idempotently.
- **Zero Peer Dependencies**: References only `Finance.Domain` and `Core.Application`.

## Side Effects
- Commits invoices, adjustments, external payments, allocations, receipts, and refunds through `IFinanceUnitOfWork`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Finance.Application.Tests/Finance.Application.Tests.csproj`

# Finance.Application

## Overview
AstraFlow CQRS commands/queries, FluentValidation validators, operational branch-scope guard, and reservation-driven receivable event handlers for Finance (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddFinanceApplication` (registers `FinanceOperationalScopeGuard` and `FinanceEntityTypeCatalog` as `IEntityTypeCatalog`), `GetAssembly()`
- **Entity Catalog (`./FinanceEntityTypeCatalog.cs`)**: Registers `finance.customer-invoice`, `finance.recorded-payment`, `finance.payment-receipt`, and `finance.payment-refund` in `IEntityTypeRegistry`
- **Abstractions (`./Abstractions/`)**: `IFinanceUnitOfWork`, `IFinanceAnalyticsRepository`
- **Authorization (`./Authorization/`)**: `FinanceOperationalScopeGuard`
- **Commands & Validators (`./Commands/`)**: `FinanceCommands.cs`, `FinanceCommandHandlers.cs`, `IssueCustomerInvoiceCommandValidator`, `RecordExternalPaymentCommandValidator`, `AllocatePaymentCommandValidator`, `IssuePaymentReceiptCommandValidator`, `RefundPaymentCommandValidator`
- **Queries (`./Queries/`)**: `FinanceQueries.cs`, `FinanceQueryHandlers.cs`, `FinanceAnalyticsQueries.cs`, `FinanceAnalyticsQueryHandlers.cs`
- **Event Handlers (`./EventHandlers/`)**: `MaterializeReservationReceivableHandler`, `ApplyReservationCommercialAdjustmentHandler`
- **DTOs (`./DTOs/`)**: `FinanceDtos.cs`, `FinanceAnalyticsDtos.cs`

## Invariants
- **Feature & Operational Scope Enforcement**: Commands and queries gate on `Finance.Enabled` (and `Finance.OnlineGateways.Enabled` where applicable) and enforce tenant/branch visibility via `FinanceOperationalScopeGuard`.
- **Event-Driven Receivable Materialization**: `MaterializeReservationReceivableHandler` and `ApplyReservationCommercialAdjustmentHandler` project reservation lifecycle/commercial adjustments into `CustomerInvoice` / `CustomerInvoiceAdjustment` idempotently.
- **Zero Peer Dependencies**: References only `Finance.Domain` and `Core.Application`.

## Side Effects
- Commits invoices, adjustments, external payments, allocations, receipts, and refunds through `IFinanceUnitOfWork`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Finance.Application.Tests/Finance.Application.Tests.csproj`

# Finance.Domain

## Overview
Domain entities, invoice/payment enums, and 7 repository contracts for SCRIPE Finance receivables (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `CustomerInvoice`, `CustomerInvoiceLine`, `CustomerInvoiceAdjustment`, `RecordedPayment`, `PaymentAllocation`, `PaymentReceipt`, `PaymentRefund`
- **Enums (`./Entities/`)**: `InvoiceStatus`, `InvoiceLineType`, `PaymentMethod`, `PaymentStatus`
- **Interfaces (`./Interfaces/`)**: `ICustomerInvoiceRepository`, `ICustomerInvoiceLineRepository`, `ICustomerInvoiceAdjustmentRepository`, `IRecordedPaymentRepository`, `IPaymentAllocationRepository`, `IPaymentReceiptRepository`, `IPaymentRefundRepository`

## Invariants
- **Tenant-Scoped Receivables Ledger**: All 7 Finance entities carry nullable `Guid? TenantId` (`HybridStrict`); invoice lines, adjustments, payment allocations, receipts, and refunds belong strictly to the owning tenant's ledger.
- **Zero Peer Dependencies**: `Finance.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and repository interfaces persisted by `FinanceDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Finance.Application.Tests/Finance.Application.Tests.csproj`

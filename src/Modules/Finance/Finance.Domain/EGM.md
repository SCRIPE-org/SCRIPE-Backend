# Finance.Domain

## Overview
Domain entities, invoice/payment enums, and 9 repository contracts for SCRIPE Finance receivables (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `CustomerInvoice`, `CustomerInvoiceLine`, `CustomerInvoiceAdjustment`, `RecordedPayment`, `PaymentAllocation`, `PaymentAllocationLine`, `PaymentReceipt`, `PaymentRefund`, `PaymentRefundLine`
- **Enums (`./Entities/`)**: `InvoiceStatus`, `InvoiceLineType`, `PaymentMethod`, `PaymentStatus`
- **Interfaces (`./Interfaces/`)**: `ICustomerInvoiceRepository`, `ICustomerInvoiceLineRepository`, `ICustomerInvoiceAdjustmentRepository`, `IRecordedPaymentRepository`, `IPaymentAllocationRepository`, `IPaymentAllocationLineRepository`, `IPaymentReceiptRepository`, `IPaymentRefundRepository`, `IPaymentRefundLineRepository`

## Invariants
- **Tenant-Scoped Receivables Ledger**: All 9 Finance entities carry nullable `Guid? TenantId` (`HybridStrict`); invoice headers, lines, adjustments, payment allocations/lines, receipts, and refunds/lines enforce explicit scope/provenance fields and belong strictly to the owning tenant's ledger.
- **Zero Peer Dependencies**: `Finance.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and repository interfaces persisted by `FinanceDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Finance.Application.Tests/Finance.Application.Tests.csproj`

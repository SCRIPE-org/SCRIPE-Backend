using Core.Application.Abstractions;

namespace Finance.Application;

/// <summary>
/// Registers Finance bounded entity types with <see cref="IEntityTypeRegistry"/> so cross-module
/// commercial provenance, lookup integrations, and entity existence verification share canonical keys.
/// </summary>
public sealed class FinanceEntityTypeCatalog : IEntityTypeCatalog
{
    public const string CustomerInvoiceKey = "finance.customer-invoice";
    public const string RecordedPaymentKey = "finance.recorded-payment";
    public const string PaymentReceiptKey = "finance.payment-receipt";
    public const string PaymentRefundKey = "finance.payment-refund";
    public const string ExpenseCategoryKey = "finance.expense-category";
    public const string ExpenseKey = "finance.expense";

    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register(
            CustomerInvoiceKey,
            "Finance",
            "Customer Invoice",
            "فاتورة العميل",
            "finance.receivables",
            hasFrontendScreen: false
        );
        registry.Register(
            RecordedPaymentKey,
            "Finance",
            "Recorded Payment",
            "الدفعة المسجلة",
            "finance.payments",
            hasFrontendScreen: false
        );
        registry.Register(
            PaymentReceiptKey,
            "Finance",
            "Payment Receipt",
            "إيصال الدفع",
            "finance.receipts",
            hasFrontendScreen: false
        );
        registry.Register(
            PaymentRefundKey,
            "Finance",
            "Payment Refund",
            "استرداد الدفع",
            "finance.refunds",
            hasFrontendScreen: false
        );
        registry.Register(
            ExpenseCategoryKey,
            "Finance",
            "Expense Category",
            "فئة المصروفات",
            "finance.expense-categories",
            hasFrontendScreen: true
        );
        registry.Register(
            ExpenseKey,
            "Finance",
            "Operating Expense",
            "مصروف تشغيلي",
            "finance.expenses",
            hasFrontendScreen: true
        );
    }
}

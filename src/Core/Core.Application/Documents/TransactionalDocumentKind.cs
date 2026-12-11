namespace Core.Application.Documents;

/// <summary>
/// Supported transactional legal/financial/operational document types generated synchronously on demand.
/// </summary>
public enum TransactionalDocumentKind
{
    Invoice = 1,
    PaymentReceipt = 2,
    Payslip = 3,
    Statement = 4,
    Certificate = 5,
}

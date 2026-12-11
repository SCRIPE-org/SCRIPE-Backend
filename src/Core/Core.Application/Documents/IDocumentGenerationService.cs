using Core.Application.Common;

namespace Core.Application.Documents;

/// <summary>
/// Request-side contract consumed by business modules to generate synchronous, branded
/// transactional documents (invoices, receipts, payslips, statements, certificates)
/// without creating background jobs or persistent artifact records.
/// </summary>
public interface IDocumentGenerationService
{
    /// <summary>
    /// Renders a transactional document synchronously using resolved tenant branding.
    /// </summary>
    Task<Result<GeneratedDocumentFile>> GenerateTransactionalDocumentAsync(
        TransactionalDocumentRequest request,
        CancellationToken ct = default
    );
}

namespace Core.Application.Documents;

/// <summary>
/// Request submitted by business modules to <see cref="IDocumentGenerationService"/> for
/// synchronous transactional document rendering without creating background jobs or stored artifacts.
/// </summary>
public sealed record TransactionalDocumentRequest(
    Guid TenantId,
    string Locale,
    TransactionalDocumentModel Model,
    DocumentFormat Format = DocumentFormat.Pdf,
    string? FileNameOverride = null,
    bool PreferTenantBranding = true
);

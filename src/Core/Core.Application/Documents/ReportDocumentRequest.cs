namespace Core.Application.Documents;

/// <summary>
/// Request submitted by business modules to <see cref="IDocumentGenerationService"/> for
/// synchronous report rendering (PDF, XLSX, CSV, TSV, or JSON) without creating background jobs
/// or persistent artifact records. Platform-scoped callers may pass <see cref="Guid.Empty"/>
/// for <see cref="TenantId"/> to render with default platform branding.
/// </summary>
public sealed record ReportDocumentRequest(
    Guid TenantId,
    string Locale,
    ReportDocumentModel Model,
    DocumentFormat Format = DocumentFormat.Pdf,
    string? FileNameOverride = null,
    bool PreferTenantBranding = true
);

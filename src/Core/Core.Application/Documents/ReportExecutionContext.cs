namespace Core.Application.Documents;

/// <summary>
/// Authorized execution context passed to an <see cref="IReportDatasetProvider"/>.
/// Providers execute under the caller's tenant DB-RLS and scope filters.
/// </summary>
public sealed record ReportExecutionContext(
    Guid TenantId,
    Guid ActorUserId,
    string Locale = "en",
    string? TimeZoneId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string? Search = null,
    IReadOnlyDictionary<string, string>? Filters = null,
    DocumentFormat RequestedFormat = DocumentFormat.Pdf,
    DocumentOrientation? Orientation = null,
    int MaxRows = 50_000,
    string? ScopeSummaryEn = null,
    string? ScopeSummaryAr = null
);

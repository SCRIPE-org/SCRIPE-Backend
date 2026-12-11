using Core.Application.Common;

namespace Core.Application.Documents;

/// <summary>
/// Provider-side contract implemented by business modules to supply authorized, tenant-scoped
/// report datasets for rendering by DataTransfer without coupling DataTransfer to module DbContexts.
/// </summary>
public interface IReportDatasetProvider
{
    /// <summary>
    /// Declarative descriptor used for catalog discovery, feature gating, and PBAC checks.
    /// </summary>
    ReportDescriptor Descriptor { get; }

    /// <summary>
    /// Queries and projects the report dataset under the caller's active tenant DB-RLS context.
    /// </summary>
    Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    );
}

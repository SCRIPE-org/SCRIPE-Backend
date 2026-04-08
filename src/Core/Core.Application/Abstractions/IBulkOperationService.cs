using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Manages async bulk import/export operations with progress tracking.
/// </summary>
public interface IBulkOperationService
{
    /// <summary>Start an import operation from an uploaded file.</summary>
    Task<BulkOperation> StartImportAsync(
        string entityType,
        Stream fileStream,
        string fileName,
        Guid? tenantId = null,
        Guid? initiatedById = null,
        CancellationToken ct = default);

    /// <summary>Start an export operation.</summary>
    Task<BulkOperation> StartExportAsync(
        string entityType,
        string? filterJson = null,
        string format = "csv",
        Guid? tenantId = null,
        Guid? initiatedById = null,
        CancellationToken ct = default);

    /// <summary>Get the current progress of an operation.</summary>
    Task<BulkOperation?> GetProgressAsync(Guid operationId, CancellationToken ct = default);

    /// <summary>Cancel a running operation.</summary>
    Task CancelAsync(Guid operationId, CancellationToken ct = default);

    /// <summary>List operations for a tenant.</summary>
    Task<List<BulkOperation>> ListAsync(Guid? tenantId = null, BulkOperationStatus? status = null, CancellationToken ct = default);
}

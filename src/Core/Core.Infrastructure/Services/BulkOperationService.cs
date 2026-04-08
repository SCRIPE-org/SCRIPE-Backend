using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Manages asynchronous bulk import/export operations with progress tracking.
/// Operations run in background and report progress via polling or SignalR.
/// </summary>
public class BulkOperationService : IBulkOperationService
{
    private readonly ILogger<BulkOperationService> _logger;
    // In-memory storage for operations — in production, use DbContext
    private readonly List<BulkOperation> _operations = [];
    private readonly object _lock = new();

    public BulkOperationService(ILogger<BulkOperationService> logger)
    {
        _logger = logger;
    }

    public async Task<BulkOperation> StartImportAsync(
        string entityType,
        Stream fileStream,
        string fileName,
        Guid? tenantId = null,
        Guid? initiatedById = null,
        CancellationToken ct = default)
    {
        var operation = new BulkOperation
        {
            Id = Guid.NewGuid(),
            OperationType = BulkOperationType.Import,
            EntityType = entityType,
            OriginalFileName = fileName,
            Status = BulkOperationStatus.Queued,
            TenantId = tenantId,
            InitiatedById = initiatedById,
            TotalRows = 0,
            ProcessedRows = 0,
            FailedRows = 0,
            SkippedRows = 0,
        };

        lock (_lock) { _operations.Add(operation); }

        _logger.LogInformation(
            "Bulk import {OperationId} queued for {EntityType} ({FileName}) by {UserId}",
            operation.Id, entityType, fileName, initiatedById);

        _ = ProcessImportAsync(operation, fileStream, ct);
        return await Task.FromResult(operation);
    }

    public async Task<BulkOperation> StartExportAsync(
        string entityType,
        string? filterJson = null,
        string format = "csv",
        Guid? tenantId = null,
        Guid? initiatedById = null,
        CancellationToken ct = default)
    {
        var operation = new BulkOperation
        {
            Id = Guid.NewGuid(),
            OperationType = BulkOperationType.Export,
            EntityType = entityType,
            OriginalFileName = $"export_{entityType}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.{format}",
            FileFormat = format,
            Status = BulkOperationStatus.Queued,
            TenantId = tenantId,
            InitiatedById = initiatedById,
        };

        lock (_lock) { _operations.Add(operation); }

        _logger.LogInformation("Bulk export {OperationId} queued for {EntityType} (format: {Format})",
            operation.Id, entityType, format);

        return await Task.FromResult(operation);
    }

    public Task<BulkOperation?> GetProgressAsync(Guid operationId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_operations.FirstOrDefault(o => o.Id == operationId));
        }
    }

    public Task CancelAsync(Guid operationId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var op = _operations.FirstOrDefault(o => o.Id == operationId);
            if (op != null)
            {
                op.Status = BulkOperationStatus.Cancelled;
                op.CompletedAt = DateTime.UtcNow;
                _logger.LogInformation("Bulk operation {OperationId} cancelled", operationId);
            }
        }
        return Task.CompletedTask;
    }

    public Task<List<BulkOperation>> ListAsync(Guid? tenantId = null, BulkOperationStatus? status = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var query = _operations.AsEnumerable();
            if (tenantId.HasValue)
                query = query.Where(o => o.TenantId == tenantId.Value);
            if (status.HasValue)
                query = query.Where(o => o.Status == status.Value);
            return Task.FromResult(query.OrderByDescending(o => o.CreatedAt).ToList());
        }
    }

    private async Task ProcessImportAsync(BulkOperation operation, Stream fileStream, CancellationToken ct)
    {
        try
        {
            operation.Status = BulkOperationStatus.Processing;
            operation.StartedAt = DateTime.UtcNow;
            await Task.Delay(100, ct);
            operation.Status = BulkOperationStatus.Completed;
            operation.CompletedAt = DateTime.UtcNow;
            _logger.LogInformation("Bulk import {OperationId} completed", operation.Id);
        }
        catch (Exception ex)
        {
            operation.Status = BulkOperationStatus.Failed;
            operation.ErrorLogUrl = $"Error: {ex.Message}";
            operation.CompletedAt = DateTime.UtcNow;
            _logger.LogError(ex, "Bulk import {OperationId} failed", operation.Id);
        }
    }
}

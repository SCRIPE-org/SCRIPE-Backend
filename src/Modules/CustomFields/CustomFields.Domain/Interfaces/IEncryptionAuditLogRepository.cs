using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// Repository interface for persisting and querying sensitive custom field access audit logs.
/// </summary>
public interface IEncryptionAuditLogRepository : IRepository<CustomFieldEncryptionAuditLog, Guid>
{
    /// <summary>
    /// Gets a paginated list of cryptographic audit logs with optional filtering.
    /// </summary>
    Task<(IReadOnlyList<CustomFieldEncryptionAuditLog> Items, int TotalCount)> GetPagedLogsAsync(
        Guid? tenantId,
        Guid? fieldDefinitionId,
        string? actorId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}

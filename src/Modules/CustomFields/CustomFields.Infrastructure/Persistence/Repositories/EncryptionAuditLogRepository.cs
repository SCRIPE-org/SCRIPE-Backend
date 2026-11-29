using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for sensitive custom field encryption and access audit logs.
/// </summary>
public class EncryptionAuditLogRepository
    : Repository<CustomFieldEncryptionAuditLog, Guid>,
        IEncryptionAuditLogRepository
{
    public EncryptionAuditLogRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<(
        IReadOnlyList<CustomFieldEncryptionAuditLog> Items,
        int TotalCount
    )> GetPagedLogsAsync(
        Guid? tenantId,
        Guid? fieldDefinitionId,
        string? actorId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = AsQueryableIgnoreFilters();

        if (tenantId.HasValue)
        {
            query = query.Where(l => l.TenantId == tenantId.Value);
        }

        if (fieldDefinitionId.HasValue)
        {
            query = query.Where(l => l.FieldDefinitionId == fieldDefinitionId.Value);
        }

        if (!string.IsNullOrWhiteSpace(actorId))
        {
            query = query.Where(l => l.ActorId == actorId);
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}

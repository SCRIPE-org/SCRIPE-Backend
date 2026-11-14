using Core.Domain.Abstractions;

namespace DataTransfer.Domain.Entities;

/// <summary>
/// Tenant-isolated external legacy identifier cross-reference map enabling idempotent re-imports
/// and parent-child FK resolution across migration workbooks without storing raw internal GUIDs in spreadsheets.
/// </summary>
public class ExternalLegacyKeyMap : AuditableEntity<Guid>, ITenantAwareEntity
{
    private Guid? _tenantId;

    public Guid? TenantId
    {
        get => _tenantId;
        init => _tenantId = value;
    }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set
        {
            if (!_tenantId.HasValue)
                _tenantId = value;
        }
    }

    public string EntityKey { get; set; } = null!;
    public string ExternalKey { get; set; } = null!;
    public Guid InternalEntityId { get; set; }
    public Guid JobId { get; set; }
}

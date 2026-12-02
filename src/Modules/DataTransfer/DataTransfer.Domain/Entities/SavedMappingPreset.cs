using Core.Domain.Abstractions;

namespace DataTransfer.Domain.Entities;

/// <summary>
/// Saved tenant column mapping + transform preset for repeatable recurring imports.
/// </summary>
public class SavedMappingPreset : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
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
    public string Name { get; set; } = null!;
    public string ImportMode { get; set; } = "Upsert";
    public string MappingJson { get; set; } = "[]";
    public bool IsDefault { get; set; }
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}

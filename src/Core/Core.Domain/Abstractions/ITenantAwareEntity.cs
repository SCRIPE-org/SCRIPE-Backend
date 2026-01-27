namespace Core.Domain.Abstractions;

/// <summary>
/// Marker interface for entities that are tenant-aware.
/// Entities implementing this interface will automatically be filtered by TenantId.
/// </summary>
public interface ITenantAwareEntity
{
    /// <summary>
    /// The tenant this entity belongs to.
    /// Null means the entity is global/system-level.
    /// </summary>
    Guid? TenantId { get; set; }
}

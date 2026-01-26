using System.ComponentModel.DataAnnotations;

namespace Core.Domain.Primitives;

/// <summary>
/// Base entity - Pure data class.
/// All behavior handled by services/interceptors.
/// </summary>
public abstract class Entity<TId> : IEntity<TId>, ISoftDeletable
    where TId : struct
{
    public TId Id { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public object GetIdValue() => Id;
}

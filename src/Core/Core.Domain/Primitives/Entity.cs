using System.ComponentModel.DataAnnotations;

namespace Core.Domain.Primitives;

/// <summary>
/// Base entity - PURE DATA CLASS following Single Responsibility Principle.
/// Contains only data properties, no behavior methods.
/// Behavior should be in Domain Services or Command Handlers.
/// </summary>
/// <typeparam name="TId">The type of the entity identifier</typeparam>
public abstract class Entity<TId> : IEntity<TId>, ISoftDeletable, IActivatable
    where TId : struct
{
    public TId Id { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public object GetId() => Id;
}

/// <summary>
/// Auditable entity - PURE DATA CLASS.
/// All behavior (setting timestamps, etc.) handled by interceptors/services.
/// </summary>
public abstract class AuditableEntity<TId> : Entity<TId>, IAuditable
    where TId : struct
{
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public Guid? ModifiedBy { get; set; }
}

/// <summary>
/// Aggregate root - PURE DATA CLASS with domain events support.
/// </summary>
public abstract class AggregateRoot<TId> : AuditableEntity<TId>
    where TId : struct
{
    private readonly List<object> _domainEvents = [];
    public IReadOnlyCollection<object> DomainEvents => _domainEvents.AsReadOnly();

    public void AddDomainEvent(object domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}

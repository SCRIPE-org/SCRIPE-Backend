namespace Core.Domain.Primitives;

/// <summary>
/// Base entity interface - marker for all entities
/// </summary>
public interface IEntity
{
    object GetIdValue();
}

/// <summary>
/// Typed entity interface
/// </summary>
public interface IEntity<TId> : IEntity
    where TId : struct
{
    TId Id { get; }
}

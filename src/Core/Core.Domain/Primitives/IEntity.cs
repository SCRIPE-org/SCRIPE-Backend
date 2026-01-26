namespace Core.Domain.Primitives;

/// <summary>
/// Marker interface for all entities. Used for generic constraints and EF Core configuration.
/// </summary>
public interface IEntity
{
    /// <summary>
    /// Entity identifier as object for generic access
    /// </summary>
    object GetId();
}

/// <summary>
/// Typed entity interface with strongly-typed ID
/// </summary>
/// <typeparam name="TId">The type of the entity identifier</typeparam>
public interface IEntity<TId> : IEntity where TId : struct
{
    /// <summary>
    /// Entity identifier
    /// </summary>
    TId Id { get; }
}

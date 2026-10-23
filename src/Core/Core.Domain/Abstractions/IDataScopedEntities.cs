namespace Core.Domain.Abstractions;

/// <summary>
/// Marker interface for entities scoped to their creator/owner (CreatedBy == CurrentUserId).
/// </summary>
public interface IOwnerScopedEntity
{
    Guid? CreatedBy { get; set; }
}

/// <summary>
/// Marker interface for entities scoped to an organizational department (DepartmentId == CurrentDepartmentId).
/// </summary>
public interface IDepartmentScopedEntity
{
    Guid? DepartmentId { get; set; }
}

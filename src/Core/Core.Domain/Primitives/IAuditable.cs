namespace Core.Domain.Primitives;

/// <summary>
/// Auditable interface - tracks creation and modification
/// </summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    Guid? CreatedBy { get; set; }
    DateTime? ModifiedAt { get; set; }
    Guid? ModifiedBy { get; set; }
}

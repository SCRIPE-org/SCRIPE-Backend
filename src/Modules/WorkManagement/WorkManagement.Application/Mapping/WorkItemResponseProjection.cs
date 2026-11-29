using AstraFlow.Mapper;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.WorkItem"/>.
/// </summary>
public class WorkItemResponseProjection
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityStatus))]
    public WorkItemStatus Status { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityPriority))]
    public WorkItemPriority Priority { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableDateTime))]
    public DateTime? DueAt { get; set; }

    public string? OwnerEntityTypeKey { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableGuid))]
    public Guid? OwnerEntityId { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableGuid))]
    public Guid? AssignedToId { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableDateTime))]
    public DateTime? CompletedAt { get; set; }

    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

using AstraFlow.Mapper;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.WorkItem"/>.
/// </summary>
public class WorkItemListProjection
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityStatus))]
    public WorkItemStatus Status { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityPriority))]
    public WorkItemPriority Priority { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableDateTime))]
    public DateTime? DueAt { get; set; }

    public string? OwnerEntityTypeKey { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityNullableGuid))]
    public Guid? AssignedToId { get; set; }

    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(WorkItemMaps), nameof(WorkItemMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

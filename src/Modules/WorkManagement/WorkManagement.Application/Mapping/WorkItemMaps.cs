using AstraFlow.Mapper;
using WorkManagement.Application.DTOs;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Application.Mapping;

/// <summary>
/// Source-generated compile-time mapper for WorkManagement WorkItem models using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments at compile time.
/// </summary>
public static partial class WorkItemMaps
{
    /// <summary>
    /// Maps a <see cref="WorkItemModel"/> to a <see cref="WorkItemDto"/>.
    /// Supports extension method invocation: <c>model.ToDto()</c> or method group <c>WorkItemMaps.ToDto</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial WorkItemDto ToDto(this WorkItemModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="WorkItem"/> into <see cref="WorkItemModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static WorkItemModel ToModel(this WorkItem entity)
    {
        if (entity is null)
            throw new ArgumentNullException(nameof(entity));

        return new WorkItemModel
        {
            Id = entity.Id.ToString("D"),
            Title = entity.Title,
            Description = entity.Description,
            Status = entity.Status.ToString(),
            Priority = entity.Priority.ToString(),
            OwnerEntityTypeKey = entity.OwnerEntityTypeKey,
            OwnerEntityId = entity.OwnerEntityId?.ToString("D"),
            AssignedToId = entity.AssignedToId?.ToString("D"),
            IsActive = entity.IsActive,
            CreatedAtUtc = entity.CreatedAt.ToString("O"),
        };
    }

    /// <summary>
    /// Maps a <see cref="WorkItem"/> domain entity directly to a <see cref="WorkItemDto"/> via <see cref="ToModel"/>.
    /// </summary>
    public static WorkItemDto ToWorkItemDto(this WorkItem entity) => entity.ToModel().ToDto();
}

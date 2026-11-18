using AstraFlow.Mapper;
using WorkManagement.Application.DTOs;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Mapping;

/// <summary>
/// Source-generated compile-time mapper for WorkManagement WorkItem models using AstraFlow 2.4.7 Roslyn generator.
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
    /// Maps a <see cref="WorkItemResponseModel"/> to a <see cref="WorkItemResponseProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial WorkItemResponseProjection ToResponseProjection(
        this WorkItemResponseModel model
    );

    /// <summary>
    /// Maps a <see cref="WorkItemResponseModel"/> to a <see cref="WorkItemListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial WorkItemListProjection ToListProjection(
        this WorkItemResponseModel model
    );

    /// <summary>Identity converter for <see cref="WorkItemStatus"/> values.</summary>
    public static WorkItemStatus IdentityStatus(WorkItemStatus value) => value;

    /// <summary>Identity converter for <see cref="WorkItemPriority"/> values.</summary>
    public static WorkItemPriority IdentityPriority(WorkItemPriority value) => value;

    /// <summary>Identity converter for nullable <see cref="Guid"/> values.</summary>
    public static Guid? IdentityNullableGuid(Guid? value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> values.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> values.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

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
    /// Converts a <see cref="WorkItem"/> entity into a flat <see cref="WorkItemResponseModel"/> with an encrypted id.
    /// </summary>
    public static WorkItemResponseModel ToResponseModel(
        this WorkItem entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new WorkItemResponseModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            Title = entity.Title,
            Description = entity.Description,
            Status = entity.Status,
            Priority = entity.Priority,
            DueAt = entity.DueAt,
            OwnerEntityTypeKey = entity.OwnerEntityTypeKey,
            OwnerEntityId = entity.OwnerEntityId,
            AssignedToId = entity.AssignedToId,
            CompletedAt = entity.CompletedAt,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a <see cref="WorkItem"/> domain entity directly to a <see cref="WorkItemDto"/> via <see cref="ToModel"/>.
    /// </summary>
    public static WorkItemDto ToWorkItemDto(this WorkItem entity) => entity.ToModel().ToDto();

    /// <summary>
    /// Maps a <see cref="WorkItem"/> domain entity to <see cref="WorkItemResponse"/> via the compile-time <see cref="ToResponseProjection"/> pipeline.
    /// </summary>
    public static WorkItemResponse ToResponse(this WorkItem entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToResponseModel(ids).ToResponseProjection();

        return new WorkItemResponse(
            dto.Id,
            dto.Title,
            dto.Description,
            dto.Status,
            dto.Priority,
            dto.DueAt,
            dto.OwnerEntityTypeKey,
            dto.OwnerEntityId,
            dto.AssignedToId,
            dto.CompletedAt,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a <see cref="WorkItem"/> domain entity to <see cref="WorkItemListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static WorkItemListResponse ToListResponse(this WorkItem entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToResponseModel(ids).ToListProjection();

        return new WorkItemListResponse(
            dto.Id,
            dto.Title,
            dto.Status,
            dto.Priority,
            dto.DueAt,
            dto.OwnerEntityTypeKey,
            dto.AssignedToId,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}

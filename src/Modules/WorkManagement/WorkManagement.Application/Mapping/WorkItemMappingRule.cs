using AstraFlow.Mapper;
using WorkManagement.Application.DTOs;

namespace WorkManagement.Application.Mapping;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Explicit mapping rule for WorkItem entity DTOs.
/// </summary>
public sealed class WorkItemMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, WorkItemResponse>(),
        ObjectMappingPair.Create<Entity, WorkItemListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public WorkItemMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(WorkItemResponse))
        {
            return new WorkItemResponse(
                _ids.Encrypt(entity.Id),
                entity.Title,
                entity.Description,
                entity.Status,
                entity.Priority,
                entity.DueAt,
                entity.OwnerEntityTypeKey,
                entity.OwnerEntityId,
                entity.AssignedToId,
                entity.CompletedAt,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(WorkItemListResponse))
        {
            return new WorkItemListResponse(
                _ids.Encrypt(entity.Id),
                entity.Title,
                entity.Status,
                entity.Priority,
                entity.DueAt,
                entity.OwnerEntityTypeKey,
                entity.AssignedToId,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        throw new InvalidOperationException(
            $"No WorkItem mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

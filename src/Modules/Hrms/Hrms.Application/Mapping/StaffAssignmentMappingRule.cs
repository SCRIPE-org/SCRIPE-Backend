using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.StaffAssignment;

/// <summary>
/// Explicit mapping rule for StaffAssignment entity DTOs.
/// </summary>
public sealed class StaffAssignmentMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, StaffAssignmentResponse>(),
        ObjectMappingPair.Create<Entity, StaffAssignmentListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public StaffAssignmentMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(StaffAssignmentListResponse))
        {
            return new StaffAssignmentListResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.OrganizationUnitId,
                entity.AssignmentType,
                entity.ValidFrom,
                entity.ValidTo
            );
        }

        if (destinationType == typeof(StaffAssignmentResponse))
        {
            return new StaffAssignmentResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.OrganizationUnitId,
                entity.AssignmentType,
                entity.ValidFrom,
                entity.ValidTo,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No StaffAssignment mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

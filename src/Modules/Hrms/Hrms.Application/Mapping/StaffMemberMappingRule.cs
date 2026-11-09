using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.StaffMember;

/// <summary>
/// Explicit mapping rule for StaffMember entity DTOs.
/// </summary>
public sealed class StaffMemberMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, StaffMemberResponse>(),
        ObjectMappingPair.Create<Entity, StaffMemberListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public StaffMemberMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(StaffMemberListResponse))
        {
            return new StaffMemberListResponse(
                _ids.Encrypt(entity.Id),
                entity.IdentityUserId.HasValue ? _ids.Encrypt(entity.IdentityUserId.Value) : null,
                entity.FirstName,
                entity.LastName,
                entity.Email,
                entity.JobTitle,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(StaffMemberResponse))
        {
            return new StaffMemberResponse(
                _ids.Encrypt(entity.Id),
                entity.IdentityUserId.HasValue ? _ids.Encrypt(entity.IdentityUserId.Value) : null,
                entity.FirstName,
                entity.LastName,
                entity.Email,
                entity.JobTitle,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No StaffMember mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

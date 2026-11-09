using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.EmploymentRecord;

/// <summary>
/// Explicit mapping rule for EmploymentRecord entity DTOs.
/// </summary>
public sealed class EmploymentRecordMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, EmploymentRecordResponse>(),
        ObjectMappingPair.Create<Entity, EmploymentRecordListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public EmploymentRecordMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(EmploymentRecordListResponse))
        {
            return new EmploymentRecordListResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.EmploymentType,
                entity.StartDate,
                entity.EndDate
            );
        }

        if (destinationType == typeof(EmploymentRecordResponse))
        {
            return new EmploymentRecordResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.EmploymentType,
                entity.StartDate,
                entity.EndDate,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No EmploymentRecord mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

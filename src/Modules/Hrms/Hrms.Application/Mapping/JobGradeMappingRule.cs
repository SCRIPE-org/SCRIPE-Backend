using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.JobGrade;

/// <summary>
/// Explicit mapping rule for JobGrade entity DTOs.
/// </summary>
public sealed class JobGradeMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, JobGradeResponse>(),
        ObjectMappingPair.Create<Entity, JobGradeListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public JobGradeMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(JobGradeListResponse))
        {
            return new JobGradeListResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Label,
                entity.Description,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(JobGradeResponse))
        {
            return new JobGradeResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Label,
                entity.Description,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No JobGrade mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}

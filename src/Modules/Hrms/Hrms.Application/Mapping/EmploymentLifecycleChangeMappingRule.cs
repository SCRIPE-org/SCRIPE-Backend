using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class EmploymentLifecycleChangeMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<EmploymentLifecycleChange, EmploymentLifecycleChangeResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public EmploymentLifecycleChangeMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not EmploymentLifecycleChange entity)
        {
            return null;
        }

        if (destinationType == typeof(EmploymentLifecycleChangeResponse))
        {
            return new EmploymentLifecycleChangeResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.ChangeType,
                entity.EffectiveDate,
                entity.Reason,
                entity.Notes,
                entity.PreviousSummary,
                entity.NewSummary,
                entity.PreviousHomeBranchId.HasValue ? _ids.Encrypt(entity.PreviousHomeBranchId.Value) : null,
                entity.NewHomeBranchId.HasValue ? _ids.Encrypt(entity.NewHomeBranchId.Value) : null,
                entity.PreviousPrimaryDepartmentId.HasValue ? _ids.Encrypt(entity.PreviousPrimaryDepartmentId.Value) : null,
                entity.NewPrimaryDepartmentId.HasValue ? _ids.Encrypt(entity.NewPrimaryDepartmentId.Value) : null,
                entity.PreviousJobDefinitionId.HasValue ? _ids.Encrypt(entity.PreviousJobDefinitionId.Value) : null,
                entity.NewJobDefinitionId.HasValue ? _ids.Encrypt(entity.NewJobDefinitionId.Value) : null,
                entity.PreviousJobGradeId.HasValue ? _ids.Encrypt(entity.PreviousJobGradeId.Value) : null,
                entity.NewJobGradeId.HasValue ? _ids.Encrypt(entity.NewJobGradeId.Value) : null,
                entity.PreviousDirectManagerId.HasValue ? _ids.Encrypt(entity.PreviousDirectManagerId.Value) : null,
                entity.NewDirectManagerId.HasValue ? _ids.Encrypt(entity.NewDirectManagerId.Value) : null,
                entity.PreviousEndDate,
                entity.NewEndDate,
                entity.CreatedAt,
                entity.CreatedBy.HasValue ? _ids.Encrypt(entity.CreatedBy.Value) : null
            );
        }

        throw new InvalidOperationException($"No mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}

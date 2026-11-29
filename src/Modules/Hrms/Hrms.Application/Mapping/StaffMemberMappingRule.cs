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
        ObjectMappingPair.Create<Entity, StaffMemberListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public StaffMemberMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(StaffMemberListResponse))
        {
            return new StaffMemberListResponse(
                _ids.Encrypt(entity.Id),
                entity.IdentityUserId.HasValue ? _ids.Encrypt(entity.IdentityUserId.Value) : null,
                entity.EmployeeCode,
                entity.FirstName,
                entity.LastName,
                entity.Email,
                entity.Phone,
                entity.JobTitle,
                entity.HireDate,
                entity.HomeBranchId.HasValue ? _ids.Encrypt(entity.HomeBranchId.Value) : null,
                entity.PrimaryDepartmentId.HasValue ? _ids.Encrypt(entity.PrimaryDepartmentId.Value) : null,
                entity.JobDefinitionId.HasValue ? _ids.Encrypt(entity.JobDefinitionId.Value) : null,
                entity.JobGradeId.HasValue ? _ids.Encrypt(entity.JobGradeId.Value) : null,
                entity.DirectManagerId.HasValue ? _ids.Encrypt(entity.DirectManagerId.Value) : null,
                entity.Status,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.EndDate,
                HomeBranchName: null,
                FullName: entity.FullName
            );
        }

        if (destinationType == typeof(StaffMemberResponse))
        {
            return new StaffMemberResponse(
                _ids.Encrypt(entity.Id),
                entity.IdentityUserId.HasValue ? _ids.Encrypt(entity.IdentityUserId.Value) : null,
                entity.EmployeeCode,
                entity.FirstName,
                entity.LastName,
                entity.Email,
                entity.Phone,
                entity.JobTitle,
                entity.HireDate,
                entity.HomeBranchId.HasValue ? _ids.Encrypt(entity.HomeBranchId.Value) : null,
                entity.PrimaryDepartmentId.HasValue ? _ids.Encrypt(entity.PrimaryDepartmentId.Value) : null,
                entity.AdditionalDepartmentIds.Select(id => _ids.Encrypt(id)).ToList(),
                entity.JobDefinitionId.HasValue ? _ids.Encrypt(entity.JobDefinitionId.Value) : null,
                entity.JobGradeId.HasValue ? _ids.Encrypt(entity.JobGradeId.Value) : null,
                entity.DirectManagerId.HasValue ? _ids.Encrypt(entity.DirectManagerId.Value) : null,
                entity.Status,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.EndDate,

                entity.TerminationReason,
                entity.TerminationNotes,
                entity.ProbationStartDate,
                entity.ProbationEndDate,
                entity.ProbationOutcome,
                entity.ProbationNotes,
                HomeBranchName: null,
                FullName: entity.FullName,
                RowVersion: BitConverter.GetBytes((entity.ModifiedAt ?? entity.CreatedAt).ToUniversalTime().Ticks));
        }

        throw new InvalidOperationException(
            $"No StaffMember mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}

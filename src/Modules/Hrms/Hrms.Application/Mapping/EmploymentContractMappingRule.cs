using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class EmploymentContractMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<EmploymentContract, EmploymentContractResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public EmploymentContractMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not EmploymentContract entity)
        {
            return null;
        }

        if (destinationType == typeof(EmploymentContractResponse))
        {
            var today = DateTime.UtcNow.Date;
            var expiringSoon = entity.IsActive && entity.EndDate.HasValue && entity.EndDate.Value >= today && entity.EndDate.Value <= today.AddDays(30);
            var isExpired = entity.EndDate.HasValue && entity.EndDate.Value < today;

            return new EmploymentContractResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.ContractNumber,
                entity.ContractType.ToString(),
                entity.Status.ToString(),
                entity.StartDate,
                entity.EndDate,
                entity.SignedDate,
                entity.JobTitle,
                entity.JobGradeId.HasValue ? _ids.Encrypt(entity.JobGradeId.Value) : null,
                entity.LegalEmployerName,
                entity.WorkingHoursPerWeek,
                entity.NoticePeriodDays,
                entity.BaseSalary,
                entity.Currency,
                entity.DocumentMediaId.HasValue ? _ids.Encrypt(entity.DocumentMediaId.Value) : null,
                entity.DocumentFileName,
                entity.Notes,
                entity.PreviousContractId.HasValue ? _ids.Encrypt(entity.PreviousContractId.Value) : null,
                entity.AmendmentReason,
                entity.IsActive,
                expiringSoon,
                isExpired,
                entity.CreatedAt
            );
        }

        return null;
    }
}

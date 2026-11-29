using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class CompensationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<CompensationRecord, CompensationRecordResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public CompensationMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not CompensationRecord entity)
        {
            return null;
        }

        if (destinationType == typeof(CompensationRecordResponse))
        {
            return new CompensationRecordResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.WageBasis,
                entity.BaseRate,
                entity.Currency,
                entity.EffectiveFrom,
                entity.EffectiveTo,
                entity.SourceContractId.HasValue ? _ids.Encrypt(entity.SourceContractId.Value) : null,
                entity.SourceContract?.ContractNumber,
                entity.ChangeReason,
                entity.Notes,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        return null;
    }
}


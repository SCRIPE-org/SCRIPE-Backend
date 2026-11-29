using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class CompensationComponentMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<CompensationComponent, CompensationComponentResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public CompensationComponentMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not CompensationComponent entity)
        {
            return null;
        }

        if (destinationType == typeof(CompensationComponentResponse))
        {
            return new CompensationComponentResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.Category,
                entity.Frequency,
                entity.Title,
                entity.Code,
                entity.Amount,
                entity.Currency,
                entity.EffectiveFrom,
                entity.EffectiveTo,
                entity.IsTaxable,
                entity.IsSubjectToSocialInsurance,
                entity.Status,
                entity.CancellationReason,
                entity.CancelledAt,
                entity.CancelledByUserId.HasValue ? _ids.Encrypt(entity.CancelledByUserId.Value) : null,
                entity.CreatedAt
            );
        }

        return null;
    }
}


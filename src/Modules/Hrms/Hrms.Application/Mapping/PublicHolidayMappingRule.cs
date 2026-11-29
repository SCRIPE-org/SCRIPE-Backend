using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class PublicHolidayMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<PublicHoliday, PublicHolidayResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public PublicHolidayMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not PublicHoliday entity)
        {
            return null;
        }

        if (destinationType == typeof(PublicHolidayResponse))
        {
            return new PublicHolidayResponse(
                _ids.Encrypt(entity.Id),
                entity.NameEn,
                entity.NameAr,
                entity.Date,
                entity.Year,
                entity.BranchId.HasValue ? _ids.Encrypt(entity.BranchId.Value) : null,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        return null;
    }
}

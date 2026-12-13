using AstraFlow.Mapper;
using Finance.Application.DTOs;

namespace Finance.Application.Mapping;

using Entity = Finance.Domain.Entities.AccountingPeriod;

/// <summary>
/// Explicit mapping rule for AccountingPeriod entity DTOs.
/// </summary>
public sealed class AccountingPeriodMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, AccountingPeriodResponse>(),
        ObjectMappingPair.Create<Entity, AccountingPeriodListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public AccountingPeriodMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(AccountingPeriodListResponse))
        {
            return new AccountingPeriodListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.LegalEntityId),
                entity.Code,
                entity.NameEn,
                entity.NameAr,
                entity.FiscalYear,
                entity.PeriodNumber,
                entity.StartDate,
                entity.EndDate,
                (int)entity.Status,
                entity.Version
            );
        }

        if (destinationType == typeof(AccountingPeriodResponse))
        {
            return new AccountingPeriodResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.LegalEntityId),
                entity.Code,
                entity.NameEn,
                entity.NameAr,
                entity.FiscalYear,
                entity.PeriodNumber,
                entity.StartDate,
                entity.EndDate,
                (int)entity.Status,
                entity.ClosedAt,
                entity.ClosedBy.HasValue ? _ids.Encrypt(entity.ClosedBy.Value) : null,
                entity.LockedAt,
                entity.LockedBy.HasValue ? _ids.Encrypt(entity.LockedBy.Value) : null,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.Version
            );
        }

        throw new InvalidOperationException(
            $"No AccountingPeriod mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}

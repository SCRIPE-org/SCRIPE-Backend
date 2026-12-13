using AstraFlow.Mapper;
using Finance.Application.DTOs;

namespace Finance.Application.Mapping;

using Entity = Finance.Domain.Entities.AccountingAccount;

/// <summary>
/// Explicit mapping rule for AccountingAccount entity DTOs.
/// </summary>
public sealed class AccountingAccountMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, AccountingAccountResponse>(),
        ObjectMappingPair.Create<Entity, AccountingAccountListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public AccountingAccountMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(AccountingAccountListResponse))
        {
            return new AccountingAccountListResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.NameEn,
                entity.NameAr,
                _ids.Encrypt(entity.LegalEntityId),
                entity.ParentAccountId.HasValue ? _ids.Encrypt(entity.ParentAccountId.Value) : null,
                entity.AccountType,
                entity.NormalBalance,
                entity.IsPostable,
                entity.IsActive,
                entity.Version
            );
        }

        if (destinationType == typeof(AccountingAccountResponse))
        {
            return new AccountingAccountResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.NameEn,
                entity.NameAr,
                _ids.Encrypt(entity.LegalEntityId),
                entity.ParentAccountId.HasValue ? _ids.Encrypt(entity.ParentAccountId.Value) : null,
                entity.AccountType,
                entity.NormalBalance,
                entity.IsPostable,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.IsActive,
                entity.Version);
        }

        throw new InvalidOperationException(
            $"No AccountingAccount mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}

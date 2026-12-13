using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Specifications;

/// <summary>
/// Search specification for AccountingAccount entities.
/// Searches account code and bilingual account names.
/// </summary>
public sealed class AccountingAccountSearchSpec : Specification<AccountingAccount>
{
    private readonly string _search;

    public AccountingAccountSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<AccountingAccount, bool>> ToExpression() =>
        e => e.Code.ToLower().Contains(_search) || e.NameEn.ToLower().Contains(_search) || e.NameAr.ToLower().Contains(_search);
}

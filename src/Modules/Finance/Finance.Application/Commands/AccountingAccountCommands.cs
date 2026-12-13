using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Finance.Application.Commands;

/// <summary>
/// Create a new accountingAccount
/// </summary>
public sealed record CreateAccountingAccountCommand(
string Code,
string NameEn,
string NameAr,
string LegalEntityId,
string? ParentAccountId,
int AccountType,
int NormalBalance,
bool IsPostable
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingAccounts:"];
}

/// <summary>
/// Update an existing accountingAccount
/// </summary>
public sealed record UpdateAccountingAccountCommand(
    string Id,
    string Code,
    string NameEn,
    string NameAr,
    string LegalEntityId,
    string? ParentAccountId,
    int AccountType,
    int NormalBalance,
    bool IsPostable,
    bool IsActive = true,
    long RowVersion = 0

) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingAccounts:"];
}

/// <summary>
/// Delete a accountingAccount (soft delete)
/// </summary>
public sealed record DeleteAccountingAccountCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingAccounts:"];
}

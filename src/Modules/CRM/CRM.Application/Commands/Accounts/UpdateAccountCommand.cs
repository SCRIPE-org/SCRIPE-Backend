using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Command to update commercial overlay metadata on an existing CRM Account.
/// </summary>
public sealed record UpdateAccountCommand(
    string Id,
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmAccountDto>,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
    public string RestrictableResource => "crm.accounts";
}

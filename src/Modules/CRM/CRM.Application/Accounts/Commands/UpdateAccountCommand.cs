using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Accounts.DTOs;

namespace CRM.Application.Accounts.Commands;

public sealed record UpdateAccountCommand(
    string Id,
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    byte[]? RowVersion = null
) : IRequest<Result<CrmAccountDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

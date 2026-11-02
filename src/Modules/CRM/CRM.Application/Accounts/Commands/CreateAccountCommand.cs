using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Accounts.DTOs;

namespace CRM.Application.Accounts.Commands;

public sealed record CreateAccountCommand(
    string PartyId,
    string? CommercialTierCode = "Standard",
    string? PreferredCurrencyCode = "SAR",
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
) : IRequest<Result<CrmAccountDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Accounts.DTOs;

namespace CRM.Application.Accounts.Commands;

public sealed record CreateAccountCommand(
    string? PartyId,
    string? CommercialTierCode = "Standard",
    string? PreferredCurrencyCode = "SAR",
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? OrganizationNameEn = null,
    string? OrganizationNameAr = null,
    string? Email = null,
    string? Phone = null,
    string? IdempotencyKey = null
) : ICommand<CrmAccountDto>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

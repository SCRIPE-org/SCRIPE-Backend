using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Command to create a new commercial CRM Account linked to a Contacts organization.
/// </summary>
public sealed record CreateAccountCommand(
    string? CanonicalContactId,
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? OrganizationNameEn = null,
    string? OrganizationNameAr = null,
    string? Email = null,
    string? Phone = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmAccountDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.accounts";
}

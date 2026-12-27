using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Contacts;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Command to create a new commercial contact reference.
/// </summary>
public sealed record CreateContactCommand(
    string? PersonContactId,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? FullNameEn = null,
    string? FullNameAr = null,
    string? Email = null,
    string? Phone = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmContactDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.contacts";
}

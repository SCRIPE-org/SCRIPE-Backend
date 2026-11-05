using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Contacts.DTOs;
using Core.Application.Idempotency;

namespace CRM.Application.Contacts.Commands;

/// <summary>
/// Command to create a new commercial contact reference.
/// </summary>
public sealed record CreateContactCommand(
    string? PersonPartyId,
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
) : ICommand<CrmContactDto>, IRequireFeature, Core.Application.Idempotency.IIdempotentCommand{
    public string? IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

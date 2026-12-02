using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Contacts;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Command to update an existing commercial contact reference.
/// </summary>
public sealed record UpdateContactCommand(
    string Id,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null,
    string? IdempotencyKey = null
)
    : ICommand<CrmContactDto>,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
    public string RestrictableResource => "crm.contacts";
}

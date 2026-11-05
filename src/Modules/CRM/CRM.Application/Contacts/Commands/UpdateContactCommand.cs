using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Contacts.DTOs;

namespace CRM.Application.Contacts.Commands;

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
) : ICommand<CrmContactDto>, IRequireFeature, IIdempotentCommand{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

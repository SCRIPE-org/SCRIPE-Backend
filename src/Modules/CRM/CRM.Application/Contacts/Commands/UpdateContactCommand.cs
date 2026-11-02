using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Contacts.DTOs;

namespace CRM.Application.Contacts.Commands;

public sealed record UpdateContactCommand(
    string Id,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    byte[]? RowVersion = null
) : IRequest<Result<CrmContactDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

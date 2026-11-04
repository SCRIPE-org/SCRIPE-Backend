using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Contacts.DTOs;

namespace CRM.Application.Contacts.Commands;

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
) : ICommand<CrmContactDto>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}

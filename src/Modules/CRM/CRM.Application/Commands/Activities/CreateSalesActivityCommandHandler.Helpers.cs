using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Parent resolution and authorization helpers for <see cref="CreateSalesActivityCommandHandler"/>.
/// </summary>
public sealed partial class CreateSalesActivityCommandHandler
{
    private async Task<
        Result<(Guid? ParentLeadId, Guid? ParentAccountId, Guid? ParentOppId, Guid? LinkedContactId)>
    > ResolveAndValidateParentsAsync(
        CreateSalesActivityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        Guid? parentLeadId = null;
        Guid? parentAccountId = null;
        Guid? parentOppId = null;
        Guid? linkedContactId = null;
        var utcNow = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decLeadId = _idEncryption.TryDecrypt(request.LeadId);
            if (!decLeadId.HasValue || decLeadId.Value == Guid.Empty)
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");

            var lead = await _leadRepository.GetByIdAsync(decLeadId.Value, ct);
            if (lead == null || lead.TenantId != tenantId || lead.IsDeleted)
            {
                return Error.NotFound("CRM_RECORD_NOT_FOUND", "The specified lead does not exist.");
            }

            if (
                !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    lead,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Lead,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this lead."
                );
            }

            parentLeadId = lead.Id;
            linkedContactId = lead.OrganizationContactId ?? lead.PersonContactId;
        }

        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAccountId = _idEncryption.TryDecrypt(request.AccountId);
            if (!decAccountId.HasValue || decAccountId.Value == Guid.Empty)
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );

            var account = await _accountRepository.GetByIdAsync(decAccountId.Value, ct);
            if (account == null || account.TenantId != tenantId || account.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified account does not exist."
                );
            }

            if (
                !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    account,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Account,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this account."
                );
            }

            parentAccountId = account.Id;
            linkedContactId ??= account.CanonicalContactId;
        }

        if (!string.IsNullOrWhiteSpace(request.OpportunityId))
        {
            var decOppId = _idEncryption.TryDecrypt(request.OpportunityId);
            if (!decOppId.HasValue || decOppId.Value == Guid.Empty)
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );

            var opp = await _opportunityRepository.GetByIdAsync(decOppId.Value, ct);
            if (opp == null || opp.TenantId != tenantId || opp.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_RECORD_NOT_FOUND",
                    "The specified opportunity does not exist."
                );
            }

            if (
                !await _visibilityPolicy.CanPerformActionOnRecordAsync(
                    opp,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    utcNow,
                    [OperationKey],
                    CrmGrantEntityType.Opportunity,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "CRM_ACCESS_DENIED",
                    "You do not have permission to log activities on this opportunity."
                );
            }

            parentOppId = opp.Id;
            linkedContactId ??= opp.CanonicalContactId;
        }

        return (parentLeadId, parentAccountId, parentOppId, linkedContactId);
    }
}

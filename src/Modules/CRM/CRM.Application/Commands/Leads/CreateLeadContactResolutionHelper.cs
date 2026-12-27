using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Owner/team validation, entity construction, and quota reservation helper for <see cref="CreateLeadCommandHandler"/>.
/// </summary>
internal static class CreateLeadContactResolutionHelper
{
    public static async Task<
        Result<(Guid OwnerUserId, Guid? OwnerTeamId)>
    > ResolveOwnerAndTeamAsync(
        CreateLeadCommand request,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmTenantReferenceGuard? referenceGuard,
        ITeamMembershipReader? teamMembershipReader,
        CancellationToken ct
    )
    {
        var ownerUserId = callerUserId;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decryptedOwner.HasValue || decryptedOwner.Value == Guid.Empty)
                return Error.Validation(
                    "CRM_INVALID_USER_ID",
                    "The specified owner user ID is invalid."
                );

            if (
                decryptedOwner.Value != callerUserId
                && !currentUser.IsSystemProtectedUser
                && !currentUser.HasPermission("crm.records.assign")
            )
            {
                return Error.Forbidden(
                    "CRM_FORBIDDEN",
                    "Assigning a new lead to another owner requires permission: crm.records.assign."
                );
            }

            if (referenceGuard != null)
            {
                var ownerErr = await referenceGuard.VerifyActiveUserAsync(
                    tenantId,
                    decryptedOwner.Value,
                    ct
                );
                if (ownerErr != null)
                    return ownerErr;
            }
            ownerUserId = decryptedOwner.Value;
        }

        Guid? ownerTeamId = request.AssignedTeamId;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeam.HasValue || decryptedTeam.Value == Guid.Empty)
                return Error.Validation(
                    "CRM_INVALID_TEAM_ID",
                    "The specified owner team ID is invalid."
                );

            if (referenceGuard != null)
            {
                var teamErr = await referenceGuard.VerifyActiveTeamAsync(
                    tenantId,
                    decryptedTeam.Value,
                    ct
                );
                if (teamErr != null)
                    return teamErr;
            }
            ownerTeamId = decryptedTeam.Value;
        }
        else if (ownerTeamId.HasValue && ownerTeamId.Value != Guid.Empty && referenceGuard != null)
        {
            var teamErr = await referenceGuard.VerifyActiveTeamAsync(
                tenantId,
                ownerTeamId.Value,
                ct
            );
            if (teamErr != null)
                return teamErr;
        }
        else if (!ownerTeamId.HasValue && teamMembershipReader != null)
        {
            var memberTeams = await teamMembershipReader.GetMemberTeamIdsAsync(
                tenantId,
                ownerUserId,
                ct
            );
            var primaryTeamId = memberTeams.FirstOrDefault();
            if (primaryTeamId != Guid.Empty)
            {
                ownerTeamId = primaryTeamId;
            }
        }

        return (ownerUserId, ownerTeamId);
    }

    public static CrmLead BuildLeadEntity(
        CreateLeadCommand request,
        Guid tenantId,
        Guid ownerUserId,
        Guid? ownerTeamId,
        CrmPipelineStage? initialLeadStage
    )
    {
        var title =
            !string.IsNullOrWhiteSpace(request.Title) ? request.Title.Trim()
            : !string.IsNullOrWhiteSpace(request.SubmissionContactName)
                ? request.SubmissionContactName.Trim()
            : !string.IsNullOrWhiteSpace(request.SubmissionCompanyName)
                ? request.SubmissionCompanyName.Trim()
            : !string.IsNullOrWhiteSpace(request.CompanyName) ? request.CompanyName.Trim()
            : "Untitled Lead";

        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();

        return new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            Title = title,
            FirstName = firstName,
            LastName = lastName,
            CompanyName = request.CompanyName?.Trim() ?? request.SubmissionCompanyName?.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant()
                ?? request.SubmissionEmail?.Trim().ToLowerInvariant(),
            Phone = request.Phone?.Trim() ?? request.SubmissionPhone?.Trim(),
            Source = request.Source?.Trim() ?? request.SourceCode?.Trim(),
            EstimatedValue = request.EstimatedValue,
            Currency = string.IsNullOrWhiteSpace(request.Currency)
                ? "SAR"
                : request.Currency.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            Status = LeadStatus.New,
            SubmissionCompanyName = request.SubmissionCompanyName?.Trim()
                ?? request.CompanyName?.Trim(),
            SubmissionContactName = request.SubmissionContactName?.Trim()
                ?? (
                    !string.IsNullOrWhiteSpace(firstName) ? $"{firstName} {lastName}".Trim() : null
                ),
            SubmissionEmail = request.SubmissionEmail?.Trim().ToLowerInvariant()
                ?? request.Email?.Trim().ToLowerInvariant(),
            SubmissionPhone = request.SubmissionPhone?.Trim() ?? request.Phone?.Trim(),
            SubmissionMessage = request.SubmissionMessage?.Trim(),
            SourceCode = request.SourceCode?.Trim() ?? request.Source?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            PipelineId = initialLeadStage?.PipelineId,
            StageId = initialLeadStage?.Id,
            StageKey = initialLeadStage?.StageKey ?? "lead.new",
            StageLabelEnSnapshot = initialLeadStage?.LabelEn ?? "New",
            StageLabelArSnapshot = initialLeadStage?.LabelAr,
            EnteredStageAtUtc = DateTime.UtcNow,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
    }

    public static async Task<Result<bool>> TryReserveLeadQuotaAsync(
        Guid tenantId,
        IFeatureChecker? featureChecker,
        IQuotaCounterService? quotaCounterService,
        CancellationToken ct
    )
    {
        if (featureChecker is not null)
        {
            var maxLeads = await featureChecker.GetLimitAsync(tenantId, "CRM.MaxLeads", ct);
            if (maxLeads == 0)
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    "Maximum active leads quota reached (0)."
                );
        }

        if (quotaCounterService is not null)
        {
            var reserved = await quotaCounterService.TryReserveSlotAsync(
                tenantId,
                QuotaResourceTypes.CrmLead,
                ct
            );
            if (!reserved)
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    "Maximum active leads quota reached."
                );
            return true;
        }

        return false;
    }
}

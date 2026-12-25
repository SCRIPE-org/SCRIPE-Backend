using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Atomic deal conversion, party provisioning, and Account/Contact reference hydration helper for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
internal static class LeadAtomicDealConversionExecutor
{
    public static async Task<Error?> ExecuteAtomicDealConversionAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        Guid callerUserId,
        IIdEncryptionService idEncryption,
        ICrmOpportunityRepository? opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmContactDirectoryWriteFacade? partyWriteFacade,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        CancellationToken ct
    )
    {
        if (opportunityRepository == null)
            return null;

        CrmPipeline? dealPipeline = null;
        if (!string.IsNullOrWhiteSpace(request.TargetDealPipelineId))
        {
            var decryptedPipe = CrmReferenceValidationHelper.DecryptRequiredId(
                idEncryption,
                request.TargetDealPipelineId,
                "CRM_PIPELINE_INVALID",
                "Target deal pipeline does not belong to the current tenant."
            );
            if (decryptedPipe.IsFailure)
                return decryptedPipe.Error;

            dealPipeline = await pipelineRepository.GetByIdWithStagesAsync(decryptedPipe.Value, ct);
            if (dealPipeline is null || dealPipeline.TenantId != tenantId)
            {
                return Error.Validation(
                    "CRM_PIPELINE_INVALID",
                    "Target deal pipeline does not belong to the current tenant."
                );
            }
        }

        await ProvisionMissingPartiesAsync(lead, partyWriteFacade, ct);
        await EnsureConvertedAccountAndContactRefsAsync(
            lead,
            tenantId,
            callerUserId,
            accountPartyRefRepository,
            contactPartyRefRepository,
            ct
        );

        dealPipeline ??= await pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var firstDealStage = dealPipeline?.Stages.OrderBy(s => s.SortOrder).FirstOrDefault();
        var dealTitle = !string.IsNullOrWhiteSpace(request.ConvertDealTitle)
            ? request.ConvertDealTitle.Trim()
            : (
                !string.IsNullOrWhiteSpace(lead.Title)
                    ? $"{lead.Title} - Deal"
                    : (
                        !string.IsNullOrWhiteSpace(lead.ContactName)
                            ? $"{lead.ContactName} - Deal"
                            : "Lead Conversion Deal"
                    )
            );

        var hasPrimaryContactParty =
            lead.PersonPartyId.HasValue && lead.PersonPartyId.Value != Guid.Empty;
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = dealTitle,
            LeadId = lead.Id,
            PipelineId = dealPipeline?.Id ?? Guid.Empty,
            StageId = firstDealStage?.Id ?? Guid.Empty,
            StageKey = firstDealStage?.StageKey ?? "default.discovery",
            StageLabelEnSnapshot = firstDealStage?.LabelEn ?? "Discovery",
            StageLabelArSnapshot = firstDealStage?.LabelAr ?? "الاستكشاف",
            PipelineVersionSnapshot = dealPipeline?.Version > 0 ? dealPipeline.Version : 1,
            Status = OpportunityStatus.Open,
            EstimatedAmount = request.EstimatedValue ?? lead.EstimatedValue ?? 0m,
            CurrencyCode = !string.IsNullOrWhiteSpace(request.Currency)
                ? request.Currency.Trim()
                : (lead.Currency ?? "SAR"),
            PartyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId,
            AccountId = lead.AccountId,
            PrimaryContactRole = hasPrimaryContactParty ? "DecisionMaker" : null,
            OwnerUserId = lead.OwnerUserId ?? callerUserId,
            OwnerTeamId = lead.OwnerTeamId,
            CreatedBy = callerUserId,
            CreatedAt = DateTime.UtcNow,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        opp.AdvanceRowVersion();

        await opportunityRepository.AddAsync(opp, ct);

        if (hasPrimaryContactParty)
        {
            await opportunityRepository.AddContactRoleAsync(
                new CrmDealContactRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp.Id,
                    ContactPartyId = lead.PersonPartyId!.Value,
                    StakeholderRole = "DecisionMaker",
                    IsPrimary = true,
                    Notes = "Auto-linked from lead conversion.",
                },
                ct
            );
        }

        opportunityRepository.AddStageHistory(
            new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opp.Id,
                PipelineId = dealPipeline?.Id ?? Guid.Empty,
                PipelineVersion = dealPipeline?.Version > 0 ? dealPipeline.Version : 1,
                FromStageKey = null,
                ToStageKey = opp.StageKey,
                FromStageLabelEnSnapshot = null,
                FromStageLabelArSnapshot = null,
                ToStageLabelEnSnapshot = opp.StageLabelEnSnapshot,
                ToStageLabelArSnapshot = opp.StageLabelArSnapshot,
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Open,
                TransitionKind = OpportunityStageTransitionKind.Created,
                UsedStageOverride = false,
                ActorUserId = callerUserId,
                OccurredAtUtc = DateTime.UtcNow,
            }
        );

        if (!lead.IsTerminal)
        {
            lead.Convert(opp.Id, lead.AccountId, lead.ConvertedContactId);
        }
        else
        {
            lead.ConvertedOpportunityId = opp.Id;
            lead.ConvertedAccountId ??= lead.AccountId;
        }

        return null;
    }

    private static async Task ProvisionMissingPartiesAsync(
        CrmLead lead,
        ICrmContactDirectoryWriteFacade? partyWriteFacade,
        CancellationToken ct
    )
    {
        if (
            partyWriteFacade == null
            || lead.VerifiedPartyId.HasValue
            || lead.OrganizationPartyId.HasValue
            || lead.PersonPartyId.HasValue
        )
            return;

        var orgName = !string.IsNullOrWhiteSpace(lead.CompanyName)
            ? lead.CompanyName.Trim()
            : lead.SubmissionCompanyName?.Trim();
        var personName = !string.IsNullOrWhiteSpace(lead.FirstName)
            ? $"{lead.FirstName} {lead.LastName}".Trim()
            : lead.SubmissionContactName?.Trim();

        Guid? provisionedOrg = !string.IsNullOrWhiteSpace(orgName)
            ? await partyWriteFacade.EnsureOrganizationContactAsync(orgName, null, ct)
            : null;
        Guid? provisionedPerson = !string.IsNullOrWhiteSpace(personName)
            ? await partyWriteFacade.EnsurePersonContactAsync(personName, null, ct)
            : null;

        var targetPartyForContacts = provisionedOrg ?? provisionedPerson;
        if (targetPartyForContacts.HasValue && targetPartyForContacts.Value != Guid.Empty)
        {
            if (!string.IsNullOrWhiteSpace(lead.Email))
                await partyWriteFacade.EnsureContactPointAsync(
                    targetPartyForContacts.Value,
                    "Email",
                    lead.Email,
                    true,
                    ct
                );
            if (!string.IsNullOrWhiteSpace(lead.Phone))
                await partyWriteFacade.EnsureContactPointAsync(
                    targetPartyForContacts.Value,
                    "Phone",
                    lead.Phone,
                    false,
                    ct
                );
        }

        if (provisionedOrg.HasValue && provisionedPerson.HasValue)
        {
            await partyWriteFacade.EnsureRelationshipAsync(
                provisionedPerson.Value,
                provisionedOrg.Value,
                "PrimaryContact",
                ct
            );
        }

        if (provisionedOrg.HasValue || provisionedPerson.HasValue)
            lead.LinkParty(provisionedOrg, provisionedPerson, lead.AccountId);
    }

    private static async Task EnsureConvertedAccountAndContactRefsAsync(
        CrmLead lead,
        Guid tenantId,
        Guid callerUserId,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        CancellationToken ct
    )
    {
        if (
            !lead.AccountId.HasValue
            && lead.OrganizationPartyId.HasValue
            && accountPartyRefRepository != null
        )
        {
            var existingAccount = await accountPartyRefRepository.GetByPartyIdAsync(
                lead.OrganizationPartyId.Value,
                ct
            );
            if (
                existingAccount != null
                && !existingAccount.IsDeleted
                && existingAccount.TenantId == tenantId
            )
            {
                lead.AccountId = existingAccount.Id;
            }
            else
            {
                var newAccount = new CrmAccountPartyRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = lead.OrganizationPartyId.Value,
                    PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId,
                    OwnerTeamId = lead.OwnerTeamId,
                };
                await accountPartyRefRepository.AddAsync(newAccount, ct);
                lead.AccountId = newAccount.Id;
            }
        }

        if (
            !lead.ConvertedContactId.HasValue
            && lead.PersonPartyId.HasValue
            && contactPartyRefRepository != null
        )
        {
            var existingContact = await contactPartyRefRepository.GetByPersonPartyIdAsync(
                lead.PersonPartyId.Value,
                ct
            );
            if (
                existingContact != null
                && !existingContact.IsDeleted
                && existingContact.TenantId == tenantId
            )
            {
                lead.ConvertedContactId = existingContact.Id;
            }
            else
            {
                var newContact = new CrmContactPartyRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonPartyId = lead.PersonPartyId.Value,
                    PrimaryAccountId = lead.AccountId,
                    JobTitleSnapshot = null,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId,
                    OwnerTeamId = lead.OwnerTeamId,
                };
                await contactPartyRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }
    }
}

using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Atomic deal conversion, contact provisioning, and Account/Contact reference hydration helper for <see cref="MoveLeadStageCommandHandler"/>.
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
        ICrmContactDirectoryWriteFacade? contactWriteFacade,
        ICrmAccountContactRefRepository? accountContactRefRepository,
        ICrmPersonContactRefRepository? personContactRefRepository,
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

        await ProvisionMissingContactsAsync(lead, contactWriteFacade, ct);
        await EnsureConvertedAccountAndContactRefsAsync(
            lead,
            tenantId,
            callerUserId,
            accountContactRefRepository,
            personContactRefRepository,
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

        var hasPrimaryContactContact =
            lead.PersonContactId.HasValue && lead.PersonContactId.Value != Guid.Empty;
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
            CanonicalContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId,
            AccountId = lead.AccountId,
            PrimaryContactRole = hasPrimaryContactContact ? "DecisionMaker" : null,
            OwnerUserId = lead.OwnerUserId ?? callerUserId,
            OwnerTeamId = lead.OwnerTeamId,
            CreatedBy = callerUserId,
            CreatedAt = DateTime.UtcNow,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        opp.AdvanceRowVersion();

        await opportunityRepository.AddAsync(opp, ct);

        if (hasPrimaryContactContact)
        {
            await opportunityRepository.AddContactRoleAsync(
                new CrmDealContactRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp.Id,
                    CanonicalContactId = lead.PersonContactId!.Value,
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

    private static async Task ProvisionMissingContactsAsync(
        CrmLead lead,
        ICrmContactDirectoryWriteFacade? contactWriteFacade,
        CancellationToken ct
    )
    {
        if (
            contactWriteFacade == null
            || lead.VerifiedContactId.HasValue
            || lead.OrganizationContactId.HasValue
            || lead.PersonContactId.HasValue
        )
            return;

        var orgName = !string.IsNullOrWhiteSpace(lead.CompanyName)
            ? lead.CompanyName.Trim()
            : lead.SubmissionCompanyName?.Trim();
        var personName = !string.IsNullOrWhiteSpace(lead.FirstName)
            ? $"{lead.FirstName} {lead.LastName}".Trim()
            : lead.SubmissionContactName?.Trim();

        Guid? provisionedOrg = !string.IsNullOrWhiteSpace(orgName)
            ? await contactWriteFacade.EnsureOrganizationContactAsync(orgName, null, ct)
            : null;
        Guid? provisionedPerson = !string.IsNullOrWhiteSpace(personName)
            ? await contactWriteFacade.EnsurePersonContactAsync(personName, null, ct)
            : null;

        var targetContactForContacts = provisionedOrg ?? provisionedPerson;
        if (targetContactForContacts.HasValue && targetContactForContacts.Value != Guid.Empty)
        {
            if (!string.IsNullOrWhiteSpace(lead.Email))
                await contactWriteFacade.EnsureContactPointAsync(
                    targetContactForContacts.Value,
                    "Email",
                    lead.Email,
                    true,
                    ct
                );
            if (!string.IsNullOrWhiteSpace(lead.Phone))
                await contactWriteFacade.EnsureContactPointAsync(
                    targetContactForContacts.Value,
                    "Phone",
                    lead.Phone,
                    false,
                    ct
                );
        }

        if (provisionedOrg.HasValue && provisionedPerson.HasValue)
        {
            await contactWriteFacade.EnsureRelationshipAsync(
                provisionedPerson.Value,
                provisionedOrg.Value,
                "PrimaryContact",
                ct
            );
        }

        if (provisionedOrg.HasValue || provisionedPerson.HasValue)
            lead.LinkContact(provisionedOrg, provisionedPerson, lead.AccountId);
    }

    private static async Task EnsureConvertedAccountAndContactRefsAsync(
        CrmLead lead,
        Guid tenantId,
        Guid callerUserId,
        ICrmAccountContactRefRepository? accountContactRefRepository,
        ICrmPersonContactRefRepository? personContactRefRepository,
        CancellationToken ct
    )
    {
        if (
            !lead.AccountId.HasValue
            && lead.OrganizationContactId.HasValue
            && accountContactRefRepository != null
        )
        {
            var existingAccount = await accountContactRefRepository.GetByContactIdAsync(
                lead.OrganizationContactId.Value,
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
                var newAccount = new CrmAccountContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CanonicalContactId = lead.OrganizationContactId.Value,
                    ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId,
                    OwnerTeamId = lead.OwnerTeamId,
                };
                await accountContactRefRepository.AddAsync(newAccount, ct);
                lead.AccountId = newAccount.Id;
            }
        }

        if (
            !lead.ConvertedContactId.HasValue
            && lead.PersonContactId.HasValue
            && personContactRefRepository != null
        )
        {
            var existingContact = await personContactRefRepository.GetByPersonContactIdAsync(
                lead.PersonContactId.Value,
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
                var newContact = new CrmPersonContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonContactId = lead.PersonContactId.Value,
                    PrimaryAccountId = lead.AccountId,
                    JobTitleSnapshot = null,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId,
                    OwnerTeamId = lead.OwnerTeamId,
                };
                await personContactRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }
    }
}

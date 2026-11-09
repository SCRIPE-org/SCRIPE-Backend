using System.Text.Json;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Party auto-provisioning, stage-gate validation, and opportunity instantiation helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task AutoProvisionPartiesForLeadAsync(CrmLead lead, CancellationToken ct)
    {
        if (
            _partyWriteFacade == null
            || lead.VerifiedPartyId.HasValue
            || lead.OrganizationPartyId.HasValue
            || lead.PersonPartyId.HasValue
        )
        {
            return;
        }

        var orgName =
            !string.IsNullOrWhiteSpace(lead.SubmissionCompanyName)
                ? lead.SubmissionCompanyName.Trim()
            : !string.IsNullOrWhiteSpace(lead.CompanyName) ? lead.CompanyName.Trim()
            : null;

        var personName =
            !string.IsNullOrWhiteSpace(lead.SubmissionContactName)
                ? lead.SubmissionContactName.Trim()
            : !string.IsNullOrWhiteSpace(lead.ContactName) ? lead.ContactName.Trim()
            : !string.IsNullOrWhiteSpace(lead.FirstName)
                ? $"{lead.FirstName} {lead.LastName}".Trim()
            : null;

        Guid? autoOrgPartyId = null;
        Guid? autoPersonPartyId = null;

        if (!string.IsNullOrWhiteSpace(orgName))
        {
            var createdOrgId = await _partyWriteFacade.EnsureOrganizationPartyAsync(
                orgName,
                null,
                ct
            );
            if (createdOrgId != Guid.Empty)
            {
                autoOrgPartyId = createdOrgId;
            }
        }

        if (!string.IsNullOrWhiteSpace(personName))
        {
            var createdPersonId = await _partyWriteFacade.EnsurePersonPartyAsync(
                personName,
                null,
                ct
            );
            if (createdPersonId != Guid.Empty)
            {
                autoPersonPartyId = createdPersonId;
            }
        }

        var targetPartyForContacts = autoOrgPartyId ?? autoPersonPartyId;
        if (targetPartyForContacts.HasValue)
        {
            if (!string.IsNullOrWhiteSpace(lead.Email))
            {
                await _partyWriteFacade.EnsureContactPointAsync(
                    targetPartyForContacts.Value,
                    "Email",
                    lead.Email,
                    true,
                    ct
                );
            }
            if (!string.IsNullOrWhiteSpace(lead.Phone))
            {
                await _partyWriteFacade.EnsureContactPointAsync(
                    targetPartyForContacts.Value,
                    "Phone",
                    lead.Phone,
                    false,
                    ct
                );
            }
        }

        if (autoOrgPartyId.HasValue && autoPersonPartyId.HasValue)
        {
            await _partyWriteFacade.EnsureRelationshipAsync(
                autoPersonPartyId.Value,
                autoOrgPartyId.Value,
                "PrimaryContact",
                ct
            );
        }

        if (autoOrgPartyId.HasValue || autoPersonPartyId.HasValue)
        {
            lead.LinkParty(autoOrgPartyId, autoPersonPartyId, lead.AccountId);
        }
    }

    private static Error? ValidateConversionStageGates(
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        Guid? effectivePartyId,
        ConvertLeadToOpportunityCommand request
    )
    {
        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (
            proposalStage != null
            && stage.SortOrder >= proposalStage.SortOrder
            && !effectivePartyId.HasValue
        )
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
            );
        }

        var priorStages = pipeline
            .Stages.Where(s =>
                s.SortOrder < stage.SortOrder
                && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
            )
            .OrderBy(s => s.SortOrder);

        foreach (var priorStage in priorStages)
        {
            try
            {
                var exitFields = JsonSerializer.Deserialize<List<string>>(
                    priorStage.RequiredExitFieldsJson!
                );
                if (exitFields is { Count: > 0 })
                {
                    foreach (var field in exitFields)
                    {
                        if (
                            string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase)
                            && !effectivePartyId.HasValue
                        )
                        {
                            return Error.Validation(
                                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                                $"A verified Account or Contact must be linked before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "estimatedAmount",
                                StringComparison.OrdinalIgnoreCase
                            )
                            && request.EstimatedAmount <= 0m
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Estimated Deal Amount is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "targetCloseDate",
                                StringComparison.OrdinalIgnoreCase
                            ) && !request.TargetCloseDate.HasValue
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Target Close Date is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "primaryContactRole",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Primary Contact Role is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }

                        if (
                            string.Equals(
                                field,
                                "solutionFitConfirmed",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            return Error.Validation(
                                "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                $"Solution Fit Confirmed is required before exiting stage '{priorStage.LabelEn}'."
                            );
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed JSON in legacy stage rows
            }
        }

        return null;
    }

    private async Task EnsureAccountAndContactPartyRefsAsync(
        CrmLead lead,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!lead.AccountId.HasValue && lead.OrganizationPartyId.HasValue)
        {
            var existingAccount = await _accountPartyRefRepository.GetByPartyIdAsync(
                lead.OrganizationPartyId.Value,
                ct
            );
            if (existingAccount != null)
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
                await _accountPartyRefRepository.AddAsync(newAccount, ct);
                lead.AccountId = newAccount.Id;
            }
        }

        if (!lead.ConvertedContactId.HasValue && lead.PersonPartyId.HasValue)
        {
            var existingContact = await _contactPartyRefRepository.GetByPersonPartyIdAsync(
                lead.PersonPartyId.Value,
                ct
            );
            if (existingContact != null)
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
                await _contactPartyRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }
    }

    private async Task<CrmOpportunity> CreateAndPersistConvertedOpportunityAsync(
        CrmLead lead,
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        ConvertLeadToOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var partyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId;
        var opportunityId = Guid.NewGuid();

        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId,
            Title = request.OpportunityTitle.Trim(),
            LeadId = lead.Id,
            AccountId = lead.AccountId,
            PartyId = partyId,
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = 1,
            OwnerUserId = lead.OwnerUserId ?? callerUserId,
            OwnerTeamId = lead.OwnerTeamId,
            DealKind = request.DealKind,
            EstimatedAmount = request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetCloseDate = request.TargetCloseDate,
            Status = OpportunityStatus.Open,
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = null,
            ToStageKey = stage.StageKey,
            FromStageLabelEnSnapshot = null,
            FromStageLabelArSnapshot = null,
            ToStageLabelEnSnapshot = stage.LabelEn,
            ToStageLabelArSnapshot = stage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            UsedStageOverride = false,
            ActorUserId = callerUserId,
            OccurredAtUtc = DateTime.UtcNow,
        };

        if (partyId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                partyId.Value,
                "OpportunityPartyLink",
                ct
            );

            if (!hasOppCorrelation)
            {
                var oppCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunity.Id,
                    PartyId = partyId.Value,
                    CorrelationKind = "OpportunityPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        lead.Convert(opportunityId, lead.AccountId, lead.ConvertedContactId);

        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);
        return opportunity;
    }
}

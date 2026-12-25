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
            var createdOrgId = await _partyWriteFacade.EnsureOrganizationContactAsync(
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
            var createdPersonId = await _partyWriteFacade.EnsurePersonContactAsync(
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
                            (
                                string.Equals(
                                    field,
                                    "targetCloseDate",
                                    StringComparison.OrdinalIgnoreCase
                                )
                                || string.Equals(
                                    field,
                                    "expectedCloseDate",
                                    StringComparison.OrdinalIgnoreCase
                                )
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
                await _contactPartyRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }
    }
}

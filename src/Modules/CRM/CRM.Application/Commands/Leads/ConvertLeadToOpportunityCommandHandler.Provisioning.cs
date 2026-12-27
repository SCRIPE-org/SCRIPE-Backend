using System.Text.Json;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Contact auto-provisioning, stage-gate validation, and opportunity instantiation helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task AutoProvisionContactsForLeadAsync(CrmLead lead, CancellationToken ct)
    {
        if (
            _contactWriteFacade == null
            || lead.VerifiedContactId.HasValue
            || lead.OrganizationContactId.HasValue
            || lead.PersonContactId.HasValue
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

        Guid? autoOrgContactId = null;
        Guid? autoPersonContactId = null;

        if (!string.IsNullOrWhiteSpace(orgName))
        {
            var createdOrgId = await _contactWriteFacade.EnsureOrganizationContactAsync(
                orgName,
                null,
                ct
            );
            if (createdOrgId != Guid.Empty)
            {
                autoOrgContactId = createdOrgId;
            }
        }

        if (!string.IsNullOrWhiteSpace(personName))
        {
            var createdPersonId = await _contactWriteFacade.EnsurePersonContactAsync(
                personName,
                null,
                ct
            );
            if (createdPersonId != Guid.Empty)
            {
                autoPersonContactId = createdPersonId;
            }
        }

        var targetContactForContacts = autoOrgContactId ?? autoPersonContactId;
        if (targetContactForContacts.HasValue)
        {
            if (!string.IsNullOrWhiteSpace(lead.Email))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    targetContactForContacts.Value,
                    "Email",
                    lead.Email,
                    true,
                    ct
                );
            }
            if (!string.IsNullOrWhiteSpace(lead.Phone))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    targetContactForContacts.Value,
                    "Phone",
                    lead.Phone,
                    false,
                    ct
                );
            }
        }

        if (autoOrgContactId.HasValue && autoPersonContactId.HasValue)
        {
            await _contactWriteFacade.EnsureRelationshipAsync(
                autoPersonContactId.Value,
                autoOrgContactId.Value,
                "PrimaryContact",
                ct
            );
        }

        if (autoOrgContactId.HasValue || autoPersonContactId.HasValue)
        {
            lead.LinkContact(autoOrgContactId, autoPersonContactId, lead.AccountId);
        }
    }

    private static Error? ValidateConversionStageGates(
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        Guid? effectiveContactId,
        ConvertLeadToOpportunityCommand request
    )
    {
        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (
            proposalStage != null
            && stage.SortOrder >= proposalStage.SortOrder
            && !effectiveContactId.HasValue
        )
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_CONTACT_REQUIRED",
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
                            string.Equals(field, "canonicalContactId", StringComparison.OrdinalIgnoreCase)
                            && !effectiveContactId.HasValue
                        )
                        {
                            return Error.Validation(
                                "CRM_OPPORTUNITY_CONTACT_REQUIRED",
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

    private async Task EnsureAccountAndPersonContactRefsAsync(
        CrmLead lead,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!lead.AccountId.HasValue && lead.OrganizationContactId.HasValue)
        {
            var existingAccount = await _accountContactRefRepository.GetByContactIdAsync(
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
                await _accountContactRefRepository.AddAsync(newAccount, ct);
                lead.AccountId = newAccount.Id;
            }
        }

        if (!lead.ConvertedContactId.HasValue && lead.PersonContactId.HasValue)
        {
            var existingContact = await _personContactRefRepository.GetByPersonContactIdAsync(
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
                await _personContactRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }
        }
    }
}

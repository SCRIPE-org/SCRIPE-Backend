using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Contact resolution, correlation tracking, idempotent replay, and payload hashing helpers for <see cref="LinkContactToLeadCommandHandler"/>.
/// </summary>
public sealed partial class LinkContactToLeadCommandHandler
{
    private async Task<(
        Error? Error,
        Guid? OrganizationContactId,
        Guid? PersonContactId
    )> ResolveAndCreateContactsIfRequestedAsync(
        CrmLead lead,
        LinkContactToLeadCommand request,
        CancellationToken ct
    )
    {
        Guid? organizationContactId = null;
        Guid? personContactId = null;

        if (!string.IsNullOrWhiteSpace(request.OrganizationContactId))
        {
            var decryptedOrg = _idEncryption.TryDecrypt(request.OrganizationContactId);
            if (decryptedOrg.HasValue && decryptedOrg.Value != Guid.Empty)
            {
                var summary = await _contactReadService.GetContactSummaryAsync(decryptedOrg.Value, ct);
                if (summary == null)
                {
                    return (
                        Error.Validation(
                            "CRM_VALIDATION_FAILED",
                            "The specified organization was not found in the current tenant."
                        ),
                        null,
                        null
                    );
                }
                organizationContactId = decryptedOrg.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PersonContactId))
        {
            var decryptedPerson = _idEncryption.TryDecrypt(request.PersonContactId);
            if (decryptedPerson.HasValue && decryptedPerson.Value != Guid.Empty)
            {
                var summary = await _contactReadService.GetContactSummaryAsync(
                    decryptedPerson.Value,
                    ct
                );
                if (summary == null)
                {
                    return (
                        Error.Validation(
                            "CRM_VALIDATION_FAILED",
                            "The specified contact person was not found in the current tenant."
                        ),
                        null,
                        null
                    );
                }
                personContactId = decryptedPerson.Value;
            }
        }

        if (request.CreateMissingContacts)
        {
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

            if (!organizationContactId.HasValue && !string.IsNullOrWhiteSpace(orgName))
            {
                organizationContactId = await _contactWriteFacade.EnsureOrganizationContactAsync(
                    orgName,
                    null,
                    ct
                );
            }

            if (!personContactId.HasValue && !string.IsNullOrWhiteSpace(personName))
            {
                personContactId = await _contactWriteFacade.EnsurePersonContactAsync(
                    personName,
                    null,
                    ct
                );
            }

            var targetContactId = personContactId ?? organizationContactId;
            if (targetContactId.HasValue)
            {
                if (!string.IsNullOrWhiteSpace(lead.Email))
                {
                    await _contactWriteFacade.EnsureContactPointAsync(
                        targetContactId.Value,
                        "Email",
                        lead.Email,
                        true,
                        ct
                    );
                }
                if (!string.IsNullOrWhiteSpace(lead.Phone))
                {
                    await _contactWriteFacade.EnsureContactPointAsync(
                        targetContactId.Value,
                        "Phone",
                        lead.Phone,
                        false,
                        ct
                    );
                }
            }

            if (organizationContactId.HasValue && personContactId.HasValue)
            {
                await _contactWriteFacade.EnsureRelationshipAsync(
                    personContactId.Value,
                    organizationContactId.Value,
                    "PrimaryContact",
                    ct
                );
            }
        }

        return (null, organizationContactId, personContactId);
    }

    private async Task<Guid?> EnsureContactRefsAndCorrelationsAsync(
        CrmLead lead,
        Guid? organizationContactId,
        Guid? personContactId,
        Guid? accountId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (organizationContactId.HasValue)
        {
            if (!accountId.HasValue)
            {
                var existingAccount = await _accountContactRefRepository.GetByContactIdAsync(
                    organizationContactId.Value,
                    ct
                );
                if (existingAccount != null)
                {
                    accountId = existingAccount.Id;
                }
                else
                {
                    var newAccount = new CrmAccountContactRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        CanonicalContactId = organizationContactId.Value,
                        ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                        OwnerUserId = lead.OwnerUserId ?? callerUserId,
                        OwnerTeamId = lead.OwnerTeamId,
                    };
                    await _accountContactRefRepository.AddAsync(newAccount, ct);
                    accountId = newAccount.Id;
                }
            }

            var hasOrgCorrelation = await _correlationRepository.ExistsAsync(
                "crm.lead",
                lead.Id,
                organizationContactId.Value,
                "OrganizationContactLink",
                ct
            );

            if (!hasOrgCorrelation)
            {
                var orgCorrelation = new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    CanonicalContactId = organizationContactId.Value,
                    CorrelationKind = "OrganizationContactLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(orgCorrelation, ct);
            }
        }

        if (personContactId.HasValue)
        {
            var existingContact = await _personContactRefRepository.GetByPersonContactIdAsync(
                personContactId.Value,
                ct
            );
            if (existingContact != null)
            {
                lead.ConvertedContactId = existingContact.Id;
            }
            else
            {
                var newContact = new CrmPersonContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonContactId = personContactId.Value,
                    PrimaryAccountId = accountId ?? lead.AccountId,
                    JobTitleSnapshot = null,
                    OwnerUserId = lead.OwnerUserId ?? callerUserId,
                    OwnerTeamId = lead.OwnerTeamId,
                };
                await _personContactRefRepository.AddAsync(newContact, ct);
                lead.ConvertedContactId = newContact.Id;
            }

            var hasPersonCorrelation = await _correlationRepository.ExistsAsync(
                "crm.lead",
                lead.Id,
                personContactId.Value,
                "PersonContactLink",
                ct
            );

            if (!hasPersonCorrelation)
            {
                var personCorrelation = new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    CanonicalContactId = personContactId.Value,
                    CorrelationKind = "PersonContactLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(personCorrelation, ct);
            }
        }

        return accountId;
    }
}

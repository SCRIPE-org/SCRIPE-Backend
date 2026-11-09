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
/// Party resolution, correlation tracking, idempotent replay, and payload hashing helpers for <see cref="LinkPartyToLeadCommandHandler"/>.
/// </summary>
public sealed partial class LinkPartyToLeadCommandHandler
{
    private async Task<(
        Error? Error,
        Guid? OrganizationPartyId,
        Guid? PersonPartyId
    )> ResolveAndCreatePartiesIfRequestedAsync(
        CrmLead lead,
        LinkPartyToLeadCommand request,
        CancellationToken ct
    )
    {
        Guid? organizationPartyId = null;
        Guid? personPartyId = null;

        if (!string.IsNullOrWhiteSpace(request.OrganizationPartyId))
        {
            var decryptedOrg = _idEncryption.TryDecrypt(request.OrganizationPartyId);
            if (decryptedOrg.HasValue && decryptedOrg.Value != Guid.Empty)
            {
                var summary = await _partyReadService.GetPartySummaryAsync(decryptedOrg.Value, ct);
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
                organizationPartyId = decryptedOrg.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PersonPartyId))
        {
            var decryptedPerson = _idEncryption.TryDecrypt(request.PersonPartyId);
            if (decryptedPerson.HasValue && decryptedPerson.Value != Guid.Empty)
            {
                var summary = await _partyReadService.GetPartySummaryAsync(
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
                personPartyId = decryptedPerson.Value;
            }
        }

        if (request.CreateMissingParties)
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

            if (!organizationPartyId.HasValue && !string.IsNullOrWhiteSpace(orgName))
            {
                organizationPartyId = await _partyWriteFacade.EnsureOrganizationPartyAsync(
                    orgName,
                    null,
                    ct
                );
            }

            if (!personPartyId.HasValue && !string.IsNullOrWhiteSpace(personName))
            {
                personPartyId = await _partyWriteFacade.EnsurePersonPartyAsync(
                    personName,
                    null,
                    ct
                );
            }

            var targetPartyId = organizationPartyId ?? personPartyId;
            if (targetPartyId.HasValue)
            {
                if (!string.IsNullOrWhiteSpace(lead.Email))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(
                        targetPartyId.Value,
                        "Email",
                        lead.Email,
                        true,
                        ct
                    );
                }
                if (!string.IsNullOrWhiteSpace(lead.Phone))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(
                        targetPartyId.Value,
                        "Phone",
                        lead.Phone,
                        false,
                        ct
                    );
                }
            }

            if (organizationPartyId.HasValue && personPartyId.HasValue)
            {
                await _partyWriteFacade.EnsureRelationshipAsync(
                    personPartyId.Value,
                    organizationPartyId.Value,
                    "PrimaryContact",
                    ct
                );
            }
        }

        return (null, organizationPartyId, personPartyId);
    }

    private async Task<Guid?> EnsurePartyRefsAndCorrelationsAsync(
        CrmLead lead,
        Guid? organizationPartyId,
        Guid? personPartyId,
        Guid? accountId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (organizationPartyId.HasValue)
        {
            if (!accountId.HasValue && !lead.AccountId.HasValue)
            {
                var existingAccount = await _accountPartyRefRepository.GetByPartyIdAsync(
                    organizationPartyId.Value,
                    ct
                );
                if (existingAccount != null)
                {
                    accountId = existingAccount.Id;
                }
                else
                {
                    var newAccount = new CrmAccountPartyRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PartyId = organizationPartyId.Value,
                        PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                        OwnerUserId = lead.OwnerUserId ?? callerUserId,
                        OwnerTeamId = lead.OwnerTeamId,
                    };
                    await _accountPartyRefRepository.AddAsync(newAccount, ct);
                    accountId = newAccount.Id;
                }
            }

            var hasOrgCorrelation = await _correlationRepository.ExistsAsync(
                "crm.lead",
                lead.Id,
                organizationPartyId.Value,
                "OrganizationPartyLink",
                ct
            );

            if (!hasOrgCorrelation)
            {
                var orgCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    PartyId = organizationPartyId.Value,
                    CorrelationKind = "OrganizationPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(orgCorrelation, ct);
            }
        }

        if (personPartyId.HasValue)
        {
            if (!lead.ConvertedContactId.HasValue)
            {
                var existingContact = await _contactPartyRefRepository.GetByPersonPartyIdAsync(
                    personPartyId.Value,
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
                        PersonPartyId = personPartyId.Value,
                        PrimaryAccountId = accountId ?? lead.AccountId,
                        JobTitleSnapshot = null,
                        OwnerUserId = lead.OwnerUserId ?? callerUserId,
                        OwnerTeamId = lead.OwnerTeamId,
                    };
                    await _contactPartyRefRepository.AddAsync(newContact, ct);
                    lead.ConvertedContactId = newContact.Id;
                }
            }

            var hasPersonCorrelation = await _correlationRepository.ExistsAsync(
                "crm.lead",
                lead.Id,
                personPartyId.Value,
                "PersonPartyLink",
                ct
            );

            if (!hasPersonCorrelation)
            {
                var personCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    PartyId = personPartyId.Value,
                    CorrelationKind = "PersonPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(personCorrelation, ct);
            }
        }

        return accountId;
    }

    private async Task<Result<CrmLeadDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cachedLead,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return CrmLeadDtoMapper.MapToDto(
            cachedLead,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(LinkPartyToLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            request.OrganizationPartyId,
            request.PersonPartyId,
            request.AccountId,
            request.CreateMissingParties,
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

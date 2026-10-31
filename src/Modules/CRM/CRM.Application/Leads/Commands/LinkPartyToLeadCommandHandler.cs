using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Leads.Commands;

public sealed class LinkPartyToLeadCommandHandler : IRequestHandler<LinkPartyToLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountPartyRefRepository _accountPartyRefRepository;
    private readonly ICrmContactPartyRefRepository _contactPartyRefRepository;
    private readonly ICrmPartyOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmPartyWriteFacade _partyWriteFacade;

    public LinkPartyToLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmAccountPartyRefRepository accountPartyRefRepository,
        ICrmContactPartyRefRepository contactPartyRefRepository,
        ICrmPartyOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmPartyReadService partyReadService,
        ICrmPartyWriteFacade partyWriteFacade)
    {
        _leadRepository = leadRepository;
        _accountPartyRefRepository = accountPartyRefRepository;
        _contactPartyRefRepository = contactPartyRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _partyReadService = partyReadService;
        _partyWriteFacade = partyWriteFacade;
    }

    public async Task<Result<CrmLeadDto>> Handle(LinkPartyToLeadCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var leadId = decryptedLeadId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        // Check for existing idempotency receipt
        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.link-party",
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            if (!string.Equals(existingReceipt.PayloadHash, payloadHash, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH", "An idempotency key collision with mismatched payload was detected.");
            }

            var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
            if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId.Value)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }

            var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
                cachedLead,
                tenantId.Value,
                callerUserId.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Lead,
                ct);

            if (!canViewCached)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }

            await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
            var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
            return CrmLeadDtoMapper.MapToDto(cachedLead, replayRestricted, _idEncryption, isReplay: true);
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (lead.IsTerminal)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", $"Cannot link parties to a lead in terminal state {lead.Status}.");
        }

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The record was modified by another user. Reload and review changes.");
                }
            }
            catch (FormatException)
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "Invalid expected row version token.");
            }
        }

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
                    return Error.Validation("CRM_VALIDATION_FAILED", "The specified organization party was not found in the current tenant.");
                }
                organizationPartyId = decryptedOrg.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PersonPartyId))
        {
            var decryptedPerson = _idEncryption.TryDecrypt(request.PersonPartyId);
            if (decryptedPerson.HasValue && decryptedPerson.Value != Guid.Empty)
            {
                var summary = await _partyReadService.GetPartySummaryAsync(decryptedPerson.Value, ct);
                if (summary == null)
                {
                    return Error.Validation("CRM_VALIDATION_FAILED", "The specified person party was not found in the current tenant.");
                }
                personPartyId = decryptedPerson.Value;
            }
        }

        // D1=B: Auto-create parties from lead intake if requested and none linked
        if (request.CreateMissingParties && !organizationPartyId.HasValue && !personPartyId.HasValue)
        {
            var orgName = !string.IsNullOrWhiteSpace(lead.SubmissionCompanyName) ? lead.SubmissionCompanyName.Trim()
                        : !string.IsNullOrWhiteSpace(lead.CompanyName) ? lead.CompanyName.Trim() : null;

            var personName = !string.IsNullOrWhiteSpace(lead.SubmissionContactName) ? lead.SubmissionContactName.Trim()
                           : !string.IsNullOrWhiteSpace(lead.ContactName) ? lead.ContactName.Trim()
                           : !string.IsNullOrWhiteSpace(lead.FirstName) ? $"{lead.FirstName} {lead.LastName}".Trim() : null;

            if (!string.IsNullOrWhiteSpace(orgName))
            {
                organizationPartyId = await _partyWriteFacade.EnsureOrganizationPartyAsync(orgName, null, ct);
            }

            if (!string.IsNullOrWhiteSpace(personName))
            {
                personPartyId = await _partyWriteFacade.EnsurePersonPartyAsync(personName, null, ct);
            }

            var targetPartyId = organizationPartyId ?? personPartyId;
            if (targetPartyId.HasValue)
            {
                if (!string.IsNullOrWhiteSpace(lead.Email))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(targetPartyId.Value, "Email", lead.Email, true, ct);
                }
                if (!string.IsNullOrWhiteSpace(lead.Phone))
                {
                    await _partyWriteFacade.EnsureContactPointAsync(targetPartyId.Value, "Phone", lead.Phone, false, ct);
                }
            }

            if (organizationPartyId.HasValue && personPartyId.HasValue)
            {
                await _partyWriteFacade.EnsureRelationshipAsync(personPartyId.Value, organizationPartyId.Value, "PrimaryContact", ct);
            }
        }

        Guid? accountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (decryptedAcc.HasValue && decryptedAcc.Value != Guid.Empty)
            {
                accountId = decryptedAcc.Value;
            }
        }

        // If organization party linked, ensure CrmAccountPartyRef exists and record correlation
        if (organizationPartyId.HasValue)
        {
            if (!accountId.HasValue && !lead.AccountId.HasValue)
            {
                var existingAccount = await _accountPartyRefRepository.GetByPartyIdAsync(organizationPartyId.Value, ct);
                if (existingAccount != null)
                {
                    accountId = existingAccount.Id;
                }
                else
                {
                    var newAccount = new CrmAccountPartyRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId.Value,
                        PartyId = organizationPartyId.Value,
                        PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                        OwnerUserId = lead.OwnerUserId ?? callerUserId.Value,
                        OwnerTeamId = lead.OwnerTeamId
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
                ct);

            if (!hasOrgCorrelation)
            {
                var orgCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    PartyId = organizationPartyId.Value,
                    CorrelationKind = "OrganizationPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow
                };
                await _correlationRepository.AddAsync(orgCorrelation, ct);
            }
        }

        // If person party linked, ensure CrmContactPartyRef exists and record correlation
        if (personPartyId.HasValue)
        {
            if (!lead.ConvertedContactId.HasValue)
            {
                var existingContact = await _contactPartyRefRepository.GetByPersonPartyIdAsync(personPartyId.Value, ct);
                if (existingContact != null)
                {
                    lead.ConvertedContactId = existingContact.Id;
                }
                else
                {
                    var newContact = new CrmContactPartyRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId.Value,
                        PersonPartyId = personPartyId.Value,
                        PrimaryAccountId = accountId ?? lead.AccountId,
                        JobTitleSnapshot = null,
                        OwnerUserId = lead.OwnerUserId ?? callerUserId.Value,
                        OwnerTeamId = lead.OwnerTeamId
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
                ct);

            if (!hasPersonCorrelation)
            {
                var personCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    CrmEntityType = "crm.lead",
                    CrmEntityId = lead.Id,
                    PartyId = personPartyId.Value,
                    CorrelationKind = "PersonPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow
                };
                await _correlationRepository.AddAsync(personCorrelation, ct);
            }
        }

        lead.LinkParty(organizationPartyId, personPartyId, accountId ?? lead.AccountId);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.link-party",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 200,
            ResponsePayloadJson = string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.leads", ct);
        return CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
    }

    private static string ComputePayloadHash(LinkPartyToLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            request.OrganizationPartyId,
            request.PersonPartyId,
            request.AccountId,
            request.CreateMissingParties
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

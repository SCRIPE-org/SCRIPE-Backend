using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="LinkContactToLeadCommand"/> that links canonical Contacts organization and person records to a CRM lead.
/// </summary>
public sealed partial class LinkContactToLeadCommandHandler
    : IRequestHandler<LinkContactToLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmPersonContactRefRepository _personContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICrmContactDirectoryWriteFacade _contactWriteFacade;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinkContactToLeadCommandHandler"/> class.
    /// </summary>
    public LinkContactToLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmAccountContactRefRepository accountContactRefRepository,
        ICrmPersonContactRefRepository personContactRefRepository,
        ICrmContactOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmContactDirectoryReadService contactReadService,
        ICrmContactDirectoryWriteFacade contactWriteFacade
    )
    {
        _leadRepository = leadRepository;
        _accountContactRefRepository = accountContactRefRepository;
        _personContactRefRepository = personContactRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactReadService = contactReadService;
        _contactWriteFacade = contactWriteFacade;
    }

    /// <summary>
    /// Executes the contact linkage workflow with optimistic concurrency and idempotency protection.
    /// </summary>
    public async Task<Result<CrmLeadDto>> Handle(
        LinkContactToLeadCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedUser && !_currentUser.HasPermission("crm.leads.qualify")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.leads.qualify."
            );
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
        if (idempotencyKey.Length is < 8 or > 128)
        {
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.link-contact",
            idempotencyKeyHash,
            ct
        );

        if (existingReceipt != null)
        {
            if (
                !CRM.Application.Common.CrmIdempotencyHelper.HashesMatch(
                    existingReceipt.PayloadHash,
                    payloadHash
                )
            )
            {
                return Error.Conflict(
                    "CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH",
                    "An idempotency key collision with mismatched payload was detected."
                );
            }

            return await BuildReplayResponseAsync(
                existingReceipt,
                leadId,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canQualify = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.leads.qualify"],
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canQualify)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (lead.IsTerminal)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                $"Cannot link Customer Account or Contact to a lead in terminal state {lead.Status}."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The record was modified by another user. Reload and review changes."
                    );
                }
            }
            catch (FormatException)
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "Invalid expected row version token."
                );
            }
        }

        var (contactResolveError, organizationContactId, personContactId) =
            await ResolveAndCreateContactsIfRequestedAsync(lead, request, ct);
        if (contactResolveError is not null)
        {
            return contactResolveError;
        }

        Guid? accountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (!decryptedAcc.HasValue || decryptedAcc.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The specified account ID is invalid."
                );
            }

            var verifiedAccount =
                await CRM.Application.Common.CrmReferenceValidationHelper.ResolveTenantAccountAsync(
                    tenantId.Value,
                    decryptedAcc.Value,
                    _accountContactRefRepository,
                    ct
                );
            if (verifiedAccount.IsFailure)
            {
                return verifiedAccount.Error;
            }
            accountId = verifiedAccount.Value.AccountId;
        }

        accountId = await EnsureContactRefsAndCorrelationsAsync(
            lead,
            organizationContactId,
            personContactId,
            accountId,
            tenantId.Value,
            callerUserId.Value,
            ct
        );

        lead.LinkContact(organizationContactId, personContactId, accountId ?? lead.AccountId);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.leads.link-contact",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 200,
            ResponsePayloadJson = CRM.Application.Common.CrmIdempotencyHelper.SerializeSnapshot(
                dto
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) =
            await CRM.Application.Common.CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                "crm.leads.link-contact",
                idempotencyKeyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    leadId,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
        }

        return dto;
    }
}

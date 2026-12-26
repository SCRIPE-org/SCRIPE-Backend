using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Creates a tenant-owned Organization Contact and profile with one relational SaveChanges transaction.
/// </summary>
public sealed class CreateOrganizationCommandHandler
    : IRequestHandler<CreateOrganizationCommand, Result<Guid>>
{
    private readonly IContactRepository _parties;
    private readonly IOrganizationProfileRepository _organizations;
    private readonly IOrganizationProfileCreateReceiptRepository _receipts;
    private readonly IContactTenantUsageStore _partyUsage;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IUserReader? _adminReader;
    private readonly ICustomerAccountReader? _customerAccountReader;
    private readonly ILocalizer? _localizer;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CreateOrganizationCommandHandler(
        IContactRepository parties,
        IOrganizationProfileRepository organizations,
        IOrganizationProfileCreateReceiptRepository receipts,
        IContactTenantUsageStore partyUsage,
        IContactsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IUserReader? adminReader = null,
        ICustomerAccountReader? customerAccountReader = null,
        ILocalizer? localizer = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _parties = parties;
        _organizations = organizations;
        _receipts = receipts;
        _partyUsage = partyUsage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _adminReader = adminReader;
        _customerAccountReader = customerAccountReader;
        _localizer = localizer;
        _quotaCounterService = quotaCounterService;
    }

    public async Task<Result<Guid>> Handle(CreateOrganizationCommand request, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var tenantId = _currentUser.TenantId.Value;
        if (request.KeyHash is not null)
        {
            var existing = await _receipts.FindAsync(tenantId, request.KeyHash, ct);
            if (existing is not null)
            {
                return request.MatchesReceiptHash(existing.RequestHash)
                    ? Result.Replay(existing.ContactId)
                    : Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        "Idempotency-Key was already used for a different request."
                    );
            }
        }

        var linkedAdminError = await ValidateLinkedAdminAsync(tenantId, request.LinkedUserId, ct);
        if (linkedAdminError is not null)
        {
            return linkedAdminError;
        }

        var linkedUserError = await ValidateLinkedUserAsync(
            tenantId,
            request.LinkedCustomerAccountId,
            ct
        );
        if (linkedUserError is not null)
        {
            return linkedUserError;
        }

        var maxParties = await _featureChecker.GetLimitAsync(
            tenantId,
            "Contacts.Contacts.MaxPerTenant",
            ct
        );
        if (!await _partyUsage.TryReserveAsync(tenantId, maxParties, ct))
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                $"Maximum party profiles limit reached ({maxParties})."
            );
        }

        var contactId = Guid.NewGuid();
        var party = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Organization,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName)
                ? request.LegalName
                : request.DisplayName,
            LinkedUserId = request.LinkedUserId,
            LinkedCustomerAccountId = request.LinkedCustomerAccountId,
        };
        var organization = new OrganizationProfile
        {
            TenantId = tenantId,
            ContactId = contactId,
            LegalName = request.LegalName,
            TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim(),
        };
        OrganizationProfileCreateReceipt? receipt = null;
        if (request.KeyHash is not null)
        {
            receipt = new OrganizationProfileCreateReceipt
            {
                TenantId = tenantId,
                KeyHash = request.KeyHash,
                RequestHash = request.RequestHash,
                ContactId = contactId,
            };
        }

        await _parties.AddAsync(party, ct);
        await _organizations.AddAsync(organization, ct);
        if (receipt is not null)
        {
            await _receipts.AddAsync(receipt, ct);
        }

        ContactCreateSaveOutcome saveOutcome;
        try
        {
            saveOutcome = await _unitOfWork.SaveContactCreateChangesAsync(ct);
        }
        catch (Exception)
        {
            // A concurrent same-key request can win the unique receipt constraint. Resolve only
            // from the durable tenant-scoped row; unrelated persistence failures still propagate.
            if (request.KeyHash is not null && !ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(
                    tenantId,
                    request.KeyHash,
                    CancellationToken.None
                );
                if (winner is not null)
                {
                    return request.MatchesReceiptHash(winner.RequestHash)
                        ? Result.Replay(winner.ContactId)
                        : Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            "Idempotency-Key was already used for a different request."
                        );
                }
            }

            throw;
        }

        if (saveOutcome == ContactCreateSaveOutcome.QuotaChangedConcurrently)
        {
            if (request.KeyHash is not null)
            {
                var winner = await _receipts.FindAsync(tenantId, request.KeyHash, ct);
                if (winner is not null)
                {
                    return request.MatchesReceiptHash(winner.RequestHash)
                        ? Result.Replay(winner.ContactId)
                        : Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            "Idempotency-Key was already used for a different request."
                        );
                }
            }

            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum party profiles limit was reached by a concurrent create."
            );
        }

        if (_quotaCounterService is not null)
        {
            await _quotaCounterService.IncrementUsedAsync(tenantId, QuotaResourceTypes.Contact, ct);
        }

        return party.Id;
    }

    private async Task<Error?> ValidateLinkedAdminAsync(
        Guid tenantId,
        Guid? adminId,
        CancellationToken ct
    )
    {
        if (!adminId.HasValue)
        {
            return null;
        }

        if (_adminReader is null)
        {
            return Error.Problem("Linked User references are unavailable.");
        }

        var result = await _adminReader.GetByIdAsync(tenantId, adminId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(
                ErrorCodes.NotFound,
                _localizer?.NotFound("admin") ?? "The linked admin was not found."
            );
    }

    private async Task<Error?> ValidateLinkedUserAsync(
        Guid tenantId,
        Guid? userId,
        CancellationToken ct
    )
    {
        if (!userId.HasValue)
        {
            return null;
        }

        if (_customerAccountReader is null)
        {
            return Error.Problem("Linked Customer Account references are unavailable.");
        }

        var result = await _customerAccountReader.GetByIdAsync(tenantId, userId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(
                ErrorCodes.NotFound,
                _localizer?.NotFound("customerAccount") ?? "The linked user was not found."
            );
    }
}

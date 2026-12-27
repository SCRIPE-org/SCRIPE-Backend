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
    private readonly IContactRepository _contacts;
    private readonly IOrganizationProfileRepository _organizations;
    private readonly IOrganizationProfileCreateReceiptRepository _receipts;
    private readonly IContactTenantUsageStore _contactUsage;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IUserReader? _userReader;
    private readonly ICustomerAccountReader? _customerAccountReader;
    private readonly ILocalizer? _localizer;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CreateOrganizationCommandHandler(
        IContactRepository contacts,
        IOrganizationProfileRepository organizations,
        IOrganizationProfileCreateReceiptRepository receipts,
        IContactTenantUsageStore contactUsage,
        IContactsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IUserReader? userReader = null,
        ICustomerAccountReader? customerAccountReader = null,
        ILocalizer? localizer = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _contacts = contacts;
        _organizations = organizations;
        _receipts = receipts;
        _contactUsage = contactUsage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _userReader = userReader;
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

        var linkedUserError = await ValidateLinkedUserAsync(tenantId, request.LinkedUserId, ct);
        if (linkedUserError is not null)
        {
            return linkedUserError;
        }

        var linkedCustomerAccountError = await ValidateLinkedCustomerAccountAsync(
            tenantId,
            request.LinkedCustomerAccountId,
            ct
        );
        if (linkedCustomerAccountError is not null)
        {
            return linkedCustomerAccountError;
        }

        var maxContacts = await _featureChecker.GetLimitAsync(
            tenantId,
            "Contacts.Contacts.MaxPerTenant",
            ct
        );
        if (!await _contactUsage.TryReserveAsync(tenantId, maxContacts, ct))
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                $"Maximum contact profiles limit reached ({maxContacts})."
            );
        }

        var contactId = Guid.NewGuid();
        var contact = new Contact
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

        await _contacts.AddAsync(contact, ct);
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
                "The maximum contact profiles limit was reached by a concurrent create."
            );
        }

        if (_quotaCounterService is not null)
        {
            await _quotaCounterService.IncrementUsedAsync(tenantId, QuotaResourceTypes.Contact, ct);
        }

        return contact.Id;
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

        if (_userReader is null)
        {
            return Error.Problem("Linked User references are unavailable.");
        }

        var result = await _userReader.GetByIdAsync(tenantId, userId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(
                ErrorCodes.NotFound,
                _localizer?.NotFound("user") ?? "The linked user was not found."
            );
    }

    private async Task<Error?> ValidateLinkedCustomerAccountAsync(
        Guid tenantId,
        Guid? customerAccountId,
        CancellationToken ct
    )
    {
        if (!customerAccountId.HasValue)
        {
            return null;
        }

        if (_customerAccountReader is null)
        {
            return Error.Problem("Linked Customer Account references are unavailable.");
        }

        var result = await _customerAccountReader.GetByIdAsync(tenantId, customerAccountId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(
                ErrorCodes.NotFound,
                _localizer?.NotFound("customerAccount") ?? "The linked user was not found."
            );
    }
}

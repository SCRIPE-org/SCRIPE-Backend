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

/// <summary>Atomically creates a tenant-owned Contact, Person profile, and idempotency receipt.</summary>
public sealed class CreatePersonCommandHandler : IRequestHandler<CreatePersonCommand, Result<Guid>>
{
    private readonly IContactRepository _contacts;
    private readonly IPersonProfileRepository _people;
    private readonly IPersonProfileCreateReceiptRepository _receipts;
    private readonly IContactTenantUsageStore _contactUsage;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _localizer;
    private readonly IUserReader? _userReader;
    private readonly ICustomerAccountReader? _customerAccountReader;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CreatePersonCommandHandler(
        IContactRepository contacts,
        IPersonProfileRepository people,
        IPersonProfileCreateReceiptRepository receipts,
        IContactTenantUsageStore contactUsage,
        IContactsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        IUserReader? userReader = null,
        ICustomerAccountReader? customerAccountReader = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _contacts = contacts;
        _people = people;
        _receipts = receipts;
        _contactUsage = contactUsage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _localizer = localizer;
        _userReader = userReader;
        _customerAccountReader = customerAccountReader;
        _quotaCounterService = quotaCounterService;
    }

    public async Task<Result<Guid>> Handle(CreatePersonCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (request.KeyHash is not null)
        {
            var existing = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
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

        var linkedUserError = await ValidateLinkedUserAsync(
            tenantId.Value,
            request.LinkedUserId,
            ct
        );
        if (linkedUserError is not null)
        {
            return linkedUserError;
        }

        var linkedCustomerAccountError = await ValidateLinkedCustomerAccountAsync(
            tenantId.Value,
            request.LinkedCustomerAccountId,
            ct
        );
        if (linkedCustomerAccountError is not null)
        {
            return linkedCustomerAccountError;
        }

        var maxContacts = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "Contacts.Contacts.MaxPerTenant",
            ct
        );
        if (!await _contactUsage.TryReserveAsync(tenantId.Value, maxContacts, ct))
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
            TenantId = tenantId.Value,
            Type = ContactType.Person,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName)
                ? request.FullName
                : request.DisplayName,
            LinkedUserId = request.LinkedUserId,
            LinkedCustomerAccountId = request.LinkedCustomerAccountId,
        };
        var person = new PersonProfile
        {
            TenantId = tenantId.Value,
            ContactId = contactId,
            FullName = request.FullName,
            GivenName = NullIfWhiteSpace(request.GivenName),
            MiddleNames = NullIfWhiteSpace(request.MiddleNames),
            FamilyName = NullIfWhiteSpace(request.FamilyName),
            DateOfBirth = NormalizeUtc(request.DateOfBirth),
            IsMinor = request.IsMinor,
        };
        await _contacts.AddAsync(contact, ct);
        await _people.AddAsync(person, ct);
        if (request.KeyHash is not null)
        {
            await _receipts.AddAsync(
                new PersonProfileCreateReceipt
                {
                    TenantId = tenantId.Value,
                    KeyHash = request.KeyHash,
                    RequestHash = request.RequestHash,
                    ContactId = contactId,
                },
                ct
            );
        }
        // All repositories use the same scoped ContactsDbContext. One SaveChanges call is
        // wrapped in EF Core's relational transaction, so root, child and receipt commit together.
        ContactCreateSaveOutcome saveOutcome;
        try
        {
            saveOutcome = await _unitOfWork.SaveContactCreateChangesAsync(ct);
        }
        catch (Exception)
        {
            // A concurrent same-key winner may have committed while this SaveChanges lost the
            // unique-key race. Resolve only from the durable tenant-scoped receipt; unrelated
            // database failures still propagate without logging request PII.
            if (request.KeyHash is not null && !ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(
                    tenantId.Value,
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
            // A same-key winner takes precedence over quota exhaustion: a client retry after a
            // lost response must replay the durable result even when the winner used the last slot.
            if (request.KeyHash is not null)
            {
                var winner = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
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
            await _quotaCounterService.IncrementUsedAsync(
                tenantId.Value,
                QuotaResourceTypes.Contact,
                ct
            );
        }

        return contactId;
    }

    private static DateTime? NormalizeUtc(DateTime? value) =>
        value.HasValue
            ? (
                value.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                    : value.Value.ToUniversalTime()
            )
            : null;

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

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
            : Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("user"));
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
            : Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("customerAccount"));
    }
}

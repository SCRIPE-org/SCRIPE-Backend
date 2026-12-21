using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>Atomically creates a tenant-owned Party, Person profile, and idempotency receipt.</summary>
public sealed class CreatePersonCommandHandler : IRequestHandler<CreatePersonCommand, Result<Guid>>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyPersonCreateReceiptRepository _receipts;
    private readonly IPartyTenantUsageStore _partyUsage;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _localizer;
    private readonly IAdminReader? _adminReader;
    private readonly ICustomerAccountReader? _customerAccountReader;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CreatePersonCommandHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyPersonCreateReceiptRepository receipts,
        IPartyTenantUsageStore partyUsage,
        IPartyKernelUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        IAdminReader? adminReader = null,
        ICustomerAccountReader? customerAccountReader = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _parties = parties;
        _people = people;
        _receipts = receipts;
        _partyUsage = partyUsage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _localizer = localizer;
        _adminReader = adminReader;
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
                return existing.RequestHash == request.RequestHash
                    ? Result.Replay(existing.PartyId)
                    : Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        "Idempotency-Key was already used for a different request."
                    );
            }
        }

        var linkedAdminError = await ValidateLinkedAdminAsync(
            tenantId.Value,
            request.LinkedAdminId,
            ct
        );
        if (linkedAdminError is not null)
        {
            return linkedAdminError;
        }

        var linkedUserError = await ValidateLinkedUserAsync(
            tenantId.Value,
            request.LinkedCustomerAccountId,
            ct
        );
        if (linkedUserError is not null)
        {
            return linkedUserError;
        }

        var maxParties = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "PartyKernel.Parties.MaxPerTenant",
            ct
        );
        if (!await _partyUsage.TryReserveAsync(tenantId.Value, maxParties, ct))
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                $"Maximum party profiles limit reached ({maxParties})."
            );
        }

        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId.Value,
            Type = PartyType.Person,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName)
                ? request.FullName
                : request.DisplayName,
            LinkedAdminId = request.LinkedAdminId,
            LinkedCustomerAccountId = request.LinkedCustomerAccountId,
        };
        var person = new PartyPerson
        {
            TenantId = tenantId.Value,
            PartyId = partyId,
            FullName = request.FullName,
            GivenName = NullIfWhiteSpace(request.GivenName),
            MiddleNames = NullIfWhiteSpace(request.MiddleNames),
            FamilyName = NullIfWhiteSpace(request.FamilyName),
            DateOfBirth = NormalizeUtc(request.DateOfBirth),
            IsMinor = request.IsMinor,
        };
        await _parties.AddAsync(party, ct);
        await _people.AddAsync(person, ct);
        if (request.KeyHash is not null)
        {
            await _receipts.AddAsync(
                new PartyPersonCreateReceipt
                {
                    TenantId = tenantId.Value,
                    KeyHash = request.KeyHash,
                    RequestHash = request.RequestHash,
                    PartyId = partyId,
                },
                ct
            );
        }
        // All repositories use the same scoped PartyKernelDbContext. One SaveChanges call is
        // wrapped in EF Core's relational transaction, so root, child and receipt commit together.
        PartyCreateSaveOutcome saveOutcome;
        try
        {
            saveOutcome = await _unitOfWork.SavePartyCreateChangesAsync(ct);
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
                    return winner.RequestHash == request.RequestHash
                        ? Result.Replay(winner.PartyId)
                        : Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            "Idempotency-Key was already used for a different request."
                        );
                }
            }

            throw;
        }

        if (saveOutcome == PartyCreateSaveOutcome.QuotaChangedConcurrently)
        {
            // A same-key winner takes precedence over quota exhaustion: a client retry after a
            // lost response must replay the durable result even when the winner used the last slot.
            if (request.KeyHash is not null)
            {
                var winner = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
                if (winner is not null)
                {
                    return winner.RequestHash == request.RequestHash
                        ? Result.Replay(winner.PartyId)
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
            await _quotaCounterService.IncrementUsedAsync(
                tenantId.Value,
                QuotaResourceTypes.Party,
                ct
            );
        }

        return partyId;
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
            return Error.Problem("Linked Admin references are unavailable.");
        }

        var result = await _adminReader.GetByIdAsync(tenantId, adminId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("admin"));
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
            return Error.Problem("Linked User references are unavailable.");
        }

        var result = await _customerAccountReader.GetByIdAsync(tenantId, userId.Value, ct);
        return result.IsSuccess
            ? null
            : Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("customerAccount"));
    }
}

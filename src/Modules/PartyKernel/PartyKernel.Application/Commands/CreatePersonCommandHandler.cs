using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using AstraFlow.Mediator;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>Atomically creates a tenant-owned Party, Person profile, and idempotency receipt.</summary>
public sealed class CreatePersonCommandHandler : IRequestHandler<CreatePersonCommand, Result<string>>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyPersonCreateReceiptRepository _receipts;
    private readonly IPartyTenantUsageStore _partyUsage;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _localizer;

    public CreatePersonCommandHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyPersonCreateReceiptRepository receipts,
        IPartyTenantUsageStore partyUsage,
        IPartyKernelUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        ILocalizer localizer)
    {
        _parties = parties;
        _people = people;
        _receipts = receipts;
        _partyUsage = partyUsage;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _localizer = localizer;
    }

    public async Task<Result<string>> Handle(CreatePersonCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var existing = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
        if (existing is not null)
        {
            return existing.RequestHash == request.RequestHash
                ? _idEncryption.Encrypt(existing.PartyId)
                : Error.Conflict(ErrorCodes.AlreadyExists, "Idempotency-Key was already used for a different request.");
        }

        var maxParties = await _featureChecker.GetLimitAsync(
            tenantId.Value, "PartyKernel.Parties.MaxPerTenant", ct);
        if (!await _partyUsage.TryReserveAsync(tenantId.Value, maxParties, ct))
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                $"Maximum party profiles limit reached ({maxParties}).");
        }

        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId.Value,
            Type = PartyType.Person,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? request.FullName : request.DisplayName
        };
        var person = new PartyPerson
        {
            TenantId = tenantId.Value,
            PartyId = partyId,
            FullName = request.FullName,
            GivenName = NullIfWhiteSpace(request.GivenName),
            MiddleNames = NullIfWhiteSpace(request.MiddleNames),
            FamilyName = NullIfWhiteSpace(request.FamilyName)
        };
        var receipt = new PartyPersonCreateReceipt
        {
            TenantId = tenantId.Value,
            KeyHash = request.KeyHash,
            RequestHash = request.RequestHash,
            PartyId = partyId
        };

        await _parties.AddAsync(party, ct);
        await _people.AddAsync(person, ct);
        await _receipts.AddAsync(receipt, ct);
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
            if (!ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(tenantId.Value, request.KeyHash, CancellationToken.None);
                if (winner is not null)
                {
                    return winner.RequestHash == request.RequestHash
                        ? _idEncryption.Encrypt(winner.PartyId)
                        : Error.Conflict(ErrorCodes.AlreadyExists, "Idempotency-Key was already used for a different request.");
                }
            }

            throw;
        }

        if (saveOutcome == PartyCreateSaveOutcome.QuotaChangedConcurrently)
        {
            // A same-key winner takes precedence over quota exhaustion: a client retry after a
            // lost response must replay the durable result even when the winner used the last slot.
            var winner = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
            if (winner is not null)
            {
                return winner.RequestHash == request.RequestHash
                    ? _idEncryption.Encrypt(winner.PartyId)
                    : Error.Conflict(ErrorCodes.AlreadyExists, "Idempotency-Key was already used for a different request.");
            }

            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum party profiles limit was reached by a concurrent create.");
        }

        return _idEncryption.Encrypt(partyId);
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}

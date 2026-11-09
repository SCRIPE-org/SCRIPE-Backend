using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>
/// Handler for CreateBookingDraftCommand (T01). Validates the resource and every distinct party
/// id fail-closed (D-25) before writing anything, then creates the single Reservation row that
/// carries the booking through its entire lifecycle (Decision Register, 2026-08-07 changelog).
/// </summary>
public sealed class CreateBookingDraftCommandHandler
    : IRequestHandler<CreateBookingDraftCommand, Result<string>>
{
    /// <summary>Only the actions this work package's 3 commands actually use are seeded (ResourceSchedulingBookingPermissionProvider) — see that provider for the naming-convention rationale (D-02 2026-08-07 changelog entry).</summary>
    private const string CreatePermission = "reservations.create";
    private const string IdempotencyOperationName = "ResourceSchedulingBooking.CreateBookingDraft";

    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly IPartyReader _partyReader;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IFeatureChecker _featureChecker;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

    public CreateBookingDraftCommandHandler(
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IBookingStatusHistoryRepository historyRepository,
        IPartyReader partyReader,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        VenueOperationalScopeGuard scope,
        IFeatureChecker featureChecker,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
    )
    {
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _historyRepository = historyRepository;
        _partyReader = partyReader;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _featureChecker = featureChecker;
        _idempotencyRepository = idempotencyRepository;
        _slotPolicyValidator = slotPolicyValidator;
    }

    public async Task<Result<string>> Handle(
        CreateBookingDraftCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // D-21: authorization is re-resolved from trusted server context at execution, before
        // commit — never from a client-supplied claim or a permission set cached at page load.
        if (!_currentUser.HasPermission(CreatePermission))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        if (request.IdempotencyKey is not null)
        {
            var keyResult = IdempotencyKey.Create(
                tenantId.Value,
                IdempotencyOperationName,
                request.IdempotencyKey
            );
            if (!keyResult.IsSuccess)
            {
                return Result.Failure<string>(keyResult.Error);
            }
        }

        var resourceId = _idEncryption.TryDecrypt(request.ResourceId);
        if (!resourceId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        }

        var resource = await _resourceRepository.GetByIdAsync(resourceId.Value, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        if (
            resource.ArchivedAtUtc.HasValue
            || resource.PublicationStatus != PublicationStatus.Published
        )
        {
            return Error.Validation(
                "resource.notPublished",
                _l[
                    "booking.resourceNotPublished",
                    "This court or space is not ready for bookings. Please complete setup first."
                ]
            );
        }

        if (request.Quantity < 1)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.quantityInvalid"]);
        }

        var startUtc = DateTime.SpecifyKind(request.RequestedStartUtc, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.RequestedEndUtc, DateTimeKind.Utc);
        if (endUtc <= startUtc)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.intervalInvalid"]);
        }

        var customerResult = await ResolvePartyAsync(tenantId.Value, request.CustomerPartyId, ct);
        if (!customerResult.IsSuccess)
        {
            return customerResult.Error;
        }

        var bookerResult = string.IsNullOrWhiteSpace(request.BookerPartyId)
            ? Result.Success(customerResult.Value)
            : await ResolvePartyAsync(tenantId.Value, request.BookerPartyId, ct);
        if (!bookerResult.IsSuccess)
        {
            return bookerResult.Error;
        }

        var payerResult = string.IsNullOrWhiteSpace(request.PayerPartyId)
            ? Result.Success(customerResult.Value)
            : await ResolvePartyAsync(tenantId.Value, request.PayerPartyId, ct);
        if (!payerResult.IsSuccess)
        {
            return payerResult.Error;
        }

        var requestFingerprint = CreateRequestFingerprint(
            resourceId.Value,
            customerResult.Value,
            bookerResult.Value,
            payerResult.Value,
            startUtc,
            endUtc,
            request.Quantity
        );

        if (request.IdempotencyKey is not null)
        {
            var existing = await _idempotencyRepository.GetAsync(
                IdempotencyOperationName,
                request.IdempotencyKey,
                ct
            );
            if (existing is not null)
            {
                return ReplayDraft(existing, requestFingerprint);
            }
        }

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                startUtc,
                endUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
            {
                return slotValidation.Error;
            }
        }

        var maxAdvanceDays = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "Venue.MaxBookingDaysInAdvance",
            ct
        );
        if (maxAdvanceDays > 0)
        {
            var daysInAdvance = (startUtc.Date - DateTime.UtcNow.Date).TotalDays;
            if (daysInAdvance > maxAdvanceDays)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l["booking.maxAdvanceDaysExceeded", new { maxDays = maxAdvanceDays }]
                );
            }
        }

        var reservationNumber = await GenerateUniqueReservationNumberAsync(ct);

        var reservation = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ReservationNumber = reservationNumber,
            // Status is not set here: T01 is the creation of the state, not a transition into it,
            // and Reservation defaults to Draft. Restating it would need a public setter, which is
            // exactly what VEN-05 removes — the T01 history row below still records the arrival.
            ResourceId = resourceId.Value,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = request.Quantity,
            CustomerPartyId = customerResult.Value,
            BookerPartyId = bookerResult.Value,
            PayerPartyId = payerResult.Value,
        };

        await _reservationRepository.AddAsync(reservation, ct);

        await _historyRepository.AddAsync(
            new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ReservationId = reservation.Id,
                FromStatus = null,
                ToStatus = ReservationStatus.Draft,
                TransitionCode = "T01",
                ActorId = _currentUser.Id,
                ActorType = "Staff",
                CorrelationId = Guid.NewGuid(),
            },
            ct
        );

        var encryptedReservationId = _idEncryption.Encrypt(reservation.Id);

        if (request.IdempotencyKey is null)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        else
        {
            var receipt = new BookingDraftIdempotencyReceipt(
                1,
                requestFingerprint,
                encryptedReservationId
            );
            await _idempotencyRepository.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId.Value,
                    IdempotencyOperationName,
                    request.IdempotencyKey,
                    Result.Success(receipt)
                ),
                ct
            );

            try
            {
                // Reservation, T01 history, and the unique receipt are committed by the same
                // SaveChanges transaction. A key race rolls back all three before replay lookup.
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Keep Application provider-agnostic: only treat a failed write as a replay when
                // a committed same-key receipt is observable after clearing the failed unit of work.
                _unitOfWork.ClearTrackingAfterFailedSave();
                var winningReceipt = await _idempotencyRepository.GetAsync(
                    IdempotencyOperationName,
                    request.IdempotencyKey,
                    ct
                );
                if (winningReceipt is null)
                {
                    throw;
                }

                return ReplayDraft(winningReceipt, requestFingerprint);
            }
        }

        return encryptedReservationId;
    }

    private Result<string> ReplayDraft(BookingIdempotencyRecord record, string requestFingerprint)
    {
        var receiptResult =
            BookingIdempotencyRecordMapper.Deserialize<BookingDraftIdempotencyReceipt>(record);
        if (!receiptResult.IsSuccess)
        {
            return Result.Failure<string>(receiptResult.Error);
        }

        var receipt = receiptResult.Value;
        if (
            !FingerprintsMatch(
                receipt.FingerprintVersion,
                receipt.RequestFingerprint,
                requestFingerprint
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.idempotencyKeyPayloadConflict"]
            );
        }

        return Result.Replay(receipt.EncryptedReservationId);
    }

    private static bool FingerprintsMatch(
        int version,
        string storedFingerprint,
        string requestFingerprint
    )
    {
        if (version != 1 || storedFingerprint.Length != 64 || requestFingerprint.Length != 64)
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(storedFingerprint),
                Convert.FromHexString(requestFingerprint)
            );
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string CreateRequestFingerprint(
        Guid resourceId,
        Guid customerPartyId,
        Guid bookerPartyId,
        Guid payerPartyId,
        DateTime startUtc,
        DateTime endUtc,
        int quantity
    )
    {
        var canonicalRequest = new DraftRequestFingerprintV1(
            1,
            resourceId,
            customerPartyId,
            bookerPartyId,
            payerPartyId,
            startUtc.Ticks,
            endUtc.Ticks,
            quantity
        );
        return Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonicalRequest))
        );
    }

    private sealed record DraftRequestFingerprintV1(
        int Version,
        Guid ResourceId,
        Guid CustomerPartyId,
        Guid BookerPartyId,
        Guid PayerPartyId,
        long RequestedStartUtcTicks,
        long RequestedEndUtcTicks,
        int Quantity
    );

    /// <summary>Decrypts and validates a party id fail-closed via IPartyReader (D-25) — a foreign or missing party id returns the identical NotFound as a malformed one, enumeration-safe.</summary>
    private async Task<Result<Guid>> ResolvePartyAsync(
        Guid tenantId,
        string encryptedPartyId,
        CancellationToken ct
    )
    {
        var partyId = _idEncryption.TryDecrypt(encryptedPartyId);
        if (!partyId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]
            );
        }

        var partyResult = await _partyReader.GetByIdAsync(tenantId, partyId.Value, ct);
        if (!partyResult.IsSuccess)
        {
            return Result.Failure<Guid>(partyResult.Error);
        }

        return Result.Success(partyResult.Value.PartyId);
    }

    private async Task<string> GenerateUniqueReservationNumberAsync(CancellationToken ct)
    {
        const int maxAttempts = 5;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var candidate = $"RES-{DateTime.UtcNow:yyyyMMdd}-{RandomSuffix(6)}";
            if (!await _reservationRepository.ReservationNumberExistsAsync(candidate, ct))
            {
                return candidate;
            }
        }

        // Astronomically unlikely (6 chars from a 32-symbol alphabet = 1B+ combinations per day)
        // to exhaust 5 attempts; fall back to a value that is unique by construction.
        return $"RES-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I ambiguity
        Span<char> buffer = stackalloc char[length];
        for (var i = 0; i < length; i++)
        {
            buffer[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        }

        return new string(buffer);
    }
}

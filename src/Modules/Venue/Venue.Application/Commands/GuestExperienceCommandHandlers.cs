using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

public sealed class ExchangeGuestSessionCommandHandler
    : IRequestHandler<ExchangeGuestSessionCommand, Result<ExchangeGuestSessionResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IPartyReader _partyReader;
    private readonly IFinanceReservationSummaryReader _financeReader;
    private readonly IFeatureChecker _featureChecker;
    private readonly GuestSessionTokenService _sessionService;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<ExchangeGuestSessionCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly Microsoft.AspNetCore.Http.IHttpContextAccessor? _httpContextAccessor;

    public ExchangeGuestSessionCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IPartyReader partyReader,
        IFinanceReservationSummaryReader financeReader,
        IFeatureChecker featureChecker,
        GuestSessionTokenService sessionService,
        IVenueUnitOfWork unitOfWork,
        ILogger<ExchangeGuestSessionCommandHandler> logger,
        ILocalizer localizer,
        Microsoft.AspNetCore.Http.IHttpContextAccessor? httpContextAccessor = null
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _partyReader = partyReader;
        _financeReader = financeReader;
        _featureChecker = featureChecker;
        _sessionService = sessionService;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<Result<ExchangeGuestSessionResponse>> Handle(
        ExchangeGuestSessionCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.Token.Trim()))
        );
        var access = await _accessRepository.GetByTokenHashAsync(tokenHash, ct);
        var nowUtc = DateTime.UtcNow;

        if (access is null || !access.IsValid(nowUtc) || !access.CanPerform("View"))
        {
            _logger.LogWarning("Guest access denied: credential invalid, expired, or revoked.");
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var tenantId = access.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            _logger.LogWarning(
                "Guest access denied: missing tenant context on GuestAccessId {GuestAccessId}.",
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        // Establish scoped tenant context for subsequent query evaluation
        if (_httpContextAccessor?.HttpContext is not null)
        {
            _httpContextAccessor.HttpContext.Items["GuestTenantId"] = tenantId.Value;
        }

        // Verify commercial feature entitlement for this tenant
        var isFeatureEnabled = await _featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Venue.GuestExperience.Enabled",
            ct
        );
        if (!isFeatureEnabled)
        {
            _logger.LogWarning(
                "Guest access denied: tenant {TenantId} is not entitled to Venue.GuestExperience (GuestAccessId {GuestAccessId}).",
                tenantId.Value,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(access.ReservationId, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            _logger.LogWarning(
                "Guest access denied: reservation {ReservationId} not found in tenant {TenantId} (GuestAccessId {GuestAccessId}).",
                access.ReservationId,
                tenantId.Value,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.TenantId != tenantId.Value || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        var profileSummaryResult = await _profileReader.GetByIdAsync(
            tenantId.Value,
            resource.FacilityResourceProfileId,
            ct
        );
        var facility = profileSummaryResult.IsSuccess
            ? await _facilityRepository.GetByIdAsync(profileSummaryResult.Value.FacilityId, ct)
            : null;
        var venueProfile =
            facility != null
                ? await _venueProfileRepository.GetByIdAsync(facility.VenueProfileId, ct)
                : null;

        // Verify operational configuration
        if (venueProfile is null || !venueProfile.EnableGuestExperience)
        {
            _logger.LogWarning(
                "Guest access denied: venue {VenueId} has guest experience disabled (GuestAccessId {GuestAccessId}).",
                venueProfile?.Id,
                access.Id
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        // Record access count and timestamp
        access.RecordAccess(nowUtc);
        await _unitOfWork.SaveChangesAsync(ct);

        // Fetch display names and financial summary without leaking internal IDs
        var partyResult = await _partyReader.GetByIdAsync(
            tenantId.Value,
            reservation.CustomerPartyId,
            ct
        );
        var customerName = partyResult.IsSuccess ? partyResult.Value.DisplayName : null;

        var financeResult = await _financeReader.GetSummaryByReservationIdAsync(
            tenantId.Value,
            reservation.Id,
            ct
        );
        GuestFinancialSummaryResponse? financialSummary = null;
        if (financeResult.IsSuccess && financeResult.Value is not null)
        {
            var f = financeResult.Value;
            financialSummary = new GuestFinancialSummaryResponse(
                f.InvoiceNumber,
                f.CurrencyCode,
                f.TotalAmount,
                f.PaidAmount,
                f.OutstandingAmount,
                f.Status
            );
        }

        var canCancel =
            access.CanPerform("Cancel")
            && venueProfile.ExposeCancellationToGuests
            && reservation.CanTransitionTo(ReservationStatus.Cancelled);
        var allowedActions = canCancel ? new[] { "View", "Cancel" } : new[] { "View" };

        var reservationView = new GuestReservationResponse(
            ReservationNumber: reservation.ReservationNumber,
            VenueName: venueProfile.Name,
            FacilityName: facility?.Name ?? venueProfile.Name,
            ResourceName: resource.Name,
            StartUtc: reservation.RequestedStartUtc,
            EndUtc: reservation.RequestedEndUtc,
            TimeZoneId: resource.SlotPolicy?.TimeZoneId ?? "UTC",
            Status: reservation.Status.ToString(),
            Quantity: reservation.Quantity,
            CustomerName: customerName,
            FinancialSummary: financialSummary,
            AllowedActions: allowedActions,
            CanCancel: canCancel,
            Instructions: venueProfile.Description
        );

        // Issue 1-hour session token
        var sessionExpiresAt =
            nowUtc.AddHours(1) < access.ExpiresAtUtc ? nowUtc.AddHours(1) : access.ExpiresAtUtc;
        var sessionToken = _sessionService.CreateSessionToken(
            access.Id,
            tenantId.Value,
            reservation.Id,
            sessionExpiresAt
        );

        _logger.LogInformation(
            "Guest session successfully exchanged for GuestAccessId {GuestAccessId}, ReservationId {ReservationId}.",
            access.Id,
            reservation.Id
        );

        return Result.Success(
            new ExchangeGuestSessionResponse(sessionToken, sessionExpiresAt, reservationView)
        );
    }
}

public sealed class CancelGuestReservationCommandHandler
    : IRequestHandler<CancelGuestReservationCommand, Result<CancelGuestReservationResponse>>
{
    private const string OperationName = "Venue.GuestCancelReservation";
    private const string ReceiptValueTypeName = "Venue.GuestCancelReservation.Receipt.v1";
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IBookingHoldRepository _holds;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly ICapacityLedgerEntryRepository _ledgerRepository;
    private readonly IResourceCapacityBucketRepository _bucketRepository;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IQuotaCounterService _quota;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<CancelGuestReservationCommandHandler> _logger;
    private readonly ILocalizer _l;

    public CancelGuestReservationCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IBookingHoldRepository holds,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IQuotaCounterService quota,
        IVenueUnitOfWork unitOfWork,
        ILogger<CancelGuestReservationCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _holds = holds;
        _historyRepository = historyRepository;
        _ledgerRepository = ledgerRepository;
        _bucketRepository = bucketRepository;
        _idempotencyRepository = idempotencyRepository;
        _quota = quota;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<CancelGuestReservationResponse>> Handle(
        CancelGuestReservationCommand request,
        CancellationToken ct
    )
    {
        var session = request.Session;
        var nowUtc = DateTime.UtcNow;

        var access = await _accessRepository.GetByIdAsync(session.GuestAccessId, ct);
        if (
            access is null
            || !access.IsValid(nowUtc)
            || access.TenantId != session.TenantId
            || access.ReservationId != session.ReservationId
        )
        {
            _logger.LogWarning(
                "Guest cancellation rejected: GuestAccessId {GuestAccessId} is invalid or expired.",
                session.GuestAccessId
            );
            return Error.NotFound(ErrorCodes.NotFound, _l["guest.linkNotFoundOrExpired"]);
        }

        if (!access.CanPerform("Cancel"))
        {
            _logger.LogWarning(
                "Guest cancellation rejected: GuestAccessId {GuestAccessId} credential does not grant Cancel action.",
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.cancellationDisabled"]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(session.ReservationId, ct);
        if (
            reservation is null
            || reservation.TenantId != session.TenantId
            || reservation.IsDeleted
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var reason = NormalizeCancellationReason(request.Reason);
        var requestFingerprint = ComputeCancellationFingerprint(
            session.TenantId,
            reservation.Id,
            reason
        );

        // Current guest access is checked before replay, then the ambient tenant filter scopes the
        // receipt lookup. Bind the replayed response to this reservation so a key reused for a
        // different reservation cannot disclose its reservation number or status. Compare the
        // effective request fingerprint as well so a reused key cannot hide a changed audit reason.
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existingRecord = await _idempotencyRepository.GetAsync(
                OperationName,
                request.IdempotencyKey,
                ct
            );
            if (existingRecord is not null)
            {
                var receipt = DeserializeGuestCancellationReceipt(existingRecord);
                if (
                    receipt is null
                    || receipt.Response is null
                    || receipt.Response.ReservationNumber != reservation.ReservationNumber
                    || !string.Equals(
                        receipt.RequestFingerprint,
                        requestFingerprint,
                        StringComparison.Ordinal
                    )
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.changeOperationConcurrent"]
                    );
                }

                return Result.Replay(receipt.Response);
            }
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.TenantId != session.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var profileSummaryResult = await _profileReader.GetByIdAsync(
            session.TenantId,
            resource.FacilityResourceProfileId,
            ct
        );
        var facility = profileSummaryResult.IsSuccess
            ? await _facilityRepository.GetByIdAsync(profileSummaryResult.Value.FacilityId, ct)
            : null;
        var venueProfile =
            facility != null
                ? await _venueProfileRepository.GetByIdAsync(facility.VenueProfileId, ct)
                : null;

        // Channel exposure check
        if (
            venueProfile is null
            || !venueProfile.EnableGuestExperience
            || !venueProfile.ExposeCancellationToGuests
        )
        {
            _logger.LogWarning(
                "Guest cancellation denied: channel exposure disabled for venue {VenueId} (GuestAccessId {GuestAccessId}).",
                venueProfile?.Id,
                access.Id
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.cancellationDisabled"]);
        }

        // Authoritative booking lifecycle rule check
        var source = reservation.Status;
        if (source == ReservationStatus.Cancelled)
        {
            return Result.Success(
                new CancelGuestReservationResponse(
                    reservation.ReservationNumber,
                    ReservationStatus.Cancelled.ToString()
                )
            );
        }

        if (!reservation.CanTransitionTo(ReservationStatus.Cancelled))
        {
            _logger.LogWarning(
                "Guest cancellation conflict: reservation {ReservationId} status {Status} cannot transition to Cancelled.",
                reservation.Id,
                source
            );
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForCancellation"]
            );
        }

        BookingHold? activeHold = null;
        if (source == ReservationStatus.Held)
        {
            activeHold = await _holds.GetActiveByReservationIdAsync(reservation.Id, ct);
        }

        var correlationId = Guid.NewGuid();
        return await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                if (
                    activeHold is not null
                    && await _holds.TryReleaseAsync(session.TenantId, activeHold.Id, txCt) == 0
                )
                {
                    return Result.Failure<CancelGuestReservationResponse>(
                        Error.Conflict(
                            ErrorCodes.ConcurrencyConflict,
                            _l["booking.changeOperationConcurrent"]
                        )
                    );
                }

                if (
                    await _reservationRepository.TryTransitionStatusAsync(
                        reservation.Id,
                        source,
                        ReservationStatus.Cancelled,
                        txCt
                    ) == 0
                )
                {
                    return Result.Failure<CancelGuestReservationResponse>(
                        Error.Conflict(
                            ErrorCodes.ConcurrencyConflict,
                            _l["booking.changeOperationConcurrent"]
                        )
                    );
                }

                reservation.TransitionTo(ReservationStatus.Cancelled);

                if (source is ReservationStatus.Held or ReservationStatus.Confirmed)
                {
                    if (
                        !await ReleaseCapacityBucketsAsync(
                            session.TenantId,
                            reservation,
                            correlationId,
                            txCt
                        )
                    )
                    {
                        return Result.Failure<CancelGuestReservationResponse>(
                            Error.Conflict(
                                ErrorCodes.ConcurrencyConflict,
                                _l["booking.changeOperationConcurrent"]
                            )
                        );
                    }
                }

                // Record BookingStatusHistory with explicit non-Identity Guest actor (Correction 5)
                var reasonText = $"[Guest Portal] {reason}";

                await _historyRepository.AddAsync(
                    new BookingStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        TenantId = session.TenantId,
                        ReservationId = reservation.Id,
                        FromStatus = source,
                        ToStatus = ReservationStatus.Cancelled,
                        TransitionCode = "T13",
                        ActorId = null, // Strictly null for non-Identity actors
                        ActorType = "Guest",
                        GuestAccessId = access.Id,
                        Reason = reasonText,
                        CorrelationId = correlationId,
                    },
                    txCt
                );

                var result = Result.Success(
                    new CancelGuestReservationResponse(
                        reservation.ReservationNumber,
                        ReservationStatus.Cancelled.ToString()
                    )
                );

                if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
                {
                    await _idempotencyRepository.AddAsync(
                        CreateGuestCancellationReceipt(
                            session.TenantId,
                            request.IdempotencyKey,
                            result.Value,
                            requestFingerprint
                        ),
                        txCt
                    );
                }

                if (activeHold is not null)
                {
                    try
                    {
                        await _quota.ReleaseReservationAsync(
                            session.TenantId,
                            QuotaResourceTypes.Reservation,
                            txCt
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Quota release failed after guest cancellation for tenant {TenantId}.",
                            session.TenantId
                        );
                    }
                }

                _logger.LogInformation(
                    "Guest cancellation succeeded for ReservationId {ReservationId} by GuestAccessId {GuestAccessId}.",
                    reservation.Id,
                    access.Id
                );

                return result;
            },
            ct
        );
    }

    private static string NormalizeCancellationReason(string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? "Cancellation initiated by customer via secure link."
            : reason.Trim();

    private static string ComputeCancellationFingerprint(
        Guid tenantId,
        Guid reservationId,
        string reason
    )
    {
        var canonicalPayload = JsonSerializer.Serialize(
            new
            {
                Version = 1,
                TenantId = tenantId,
                ReservationId = reservationId,
                Reason = reason,
            }
        );

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload)));
    }

    private static BookingIdempotencyRecord CreateGuestCancellationReceipt(
        Guid tenantId,
        string key,
        CancelGuestReservationResponse response,
        string requestFingerprint
    )
    {
        var receipt = new GuestCancellationReceiptV1(requestFingerprint, response);
        return new BookingIdempotencyRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationName = OperationName,
            Key = key,
            IsSuccess = true,
            ValueJson = JsonSerializer.Serialize(receipt),
            ValueTypeName = ReceiptValueTypeName,
        };
    }

    private static GuestCancellationReceiptV1? DeserializeGuestCancellationReceipt(
        BookingIdempotencyRecord record
    )
    {
        if (
            !record.IsSuccess
            || record.ValueTypeName != ReceiptValueTypeName
            || string.IsNullOrWhiteSpace(record.ValueJson)
        )
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GuestCancellationReceiptV1>(record.ValueJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record GuestCancellationReceiptV1(
        string RequestFingerprint,
        CancelGuestReservationResponse Response
    );

    private async Task<bool> ReleaseCapacityBucketsAsync(
        Guid tenantId,
        Reservation reservation,
        Guid correlationId,
        CancellationToken ct
    )
    {
        var interval = new Core.Domain.Primitives.TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc)
        );

        var allocationKeys = ConflictEvaluator.DeriveLockOrder([reservation.ResourceId], interval);

        foreach (var key in allocationKeys)
        {
            var bucket = await _bucketRepository.GetExistingAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                ct
            );

            if (bucket is null || bucket.ConsumedQuantity < reservation.Quantity)
            {
                return false;
            }

            var updated = await _bucketRepository.TryApplyDeltaAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                bucket.ConsumedQuantity - reservation.Quantity,
                bucket.Version,
                ct
            );

            if (updated != 1)
            {
                return false;
            }

            await _ledgerRepository.AddAsync(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = reservation.ResourceId,
                    ReservationId = reservation.Id,
                    BucketStartUtc = key.BucketStartUtc,
                    DeltaQuantity = -reservation.Quantity,
                    Reason = CapacityLedgerEntryReason.ReservationCancelled,
                },
                ct
            );
        }

        return true;
    }
}

public sealed class GenerateGuestAccessCommandHandler
    : IRequestHandler<GenerateGuestAccessCommand, Result<GenerateGuestAccessResponse>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly IFacilityRepository _facilityRepository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<GenerateGuestAccessCommandHandler> _logger;
    private readonly ILocalizer _l;

    public GenerateGuestAccessCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ISchedulableResourceRepository resourceRepository,
        IFacilityResourceProfileReader profileReader,
        IFacilityRepository facilityRepository,
        IVenueProfileRepository venueProfileRepository,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        IVenueUnitOfWork unitOfWork,
        ILogger<GenerateGuestAccessCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _resourceRepository = resourceRepository;
        _profileReader = profileReader;
        _facilityRepository = facilityRepository;
        _venueProfileRepository = venueProfileRepository;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<GenerateGuestAccessResponse>> Handle(
        GenerateGuestAccessCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["auth.tenantContextRequired"]
            );
        }

        var isFeatureEnabled = await _featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Venue.GuestExperience.Enabled",
            ct
        );
        if (!isFeatureEnabled)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["guest.featureNotLicensed"]);
        }

        var reservationId = _idEncryption.TryDecrypt(request.EncryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var profileSummaryResult = await _profileReader.GetByIdAsync(
            tenantId.Value,
            resource.FacilityResourceProfileId,
            ct
        );
        var facility = profileSummaryResult.IsSuccess
            ? await _facilityRepository.GetByIdAsync(profileSummaryResult.Value.FacilityId, ct)
            : null;
        var venueProfile =
            facility != null
                ? await _venueProfileRepository.GetByIdAsync(facility.VenueProfileId, ct)
                : null;

        if (venueProfile is null || !venueProfile.EnableGuestExperience)
        {
            return Error.Validation(ErrorCodes.Forbidden, _l["guest.channelDisabledForVenue"]);
        }

        var nowUtc = DateTime.UtcNow;

        // Revoke any existing active access credential
        var existingActive = await _accessRepository.GetActiveByReservationIdAsync(
            tenantId.Value,
            reservation.Id,
            ct
        );
        if (existingActive is not null)
        {
            existingActive.Revoke("Regenerated by operator", nowUtc);
        }

        // Generate 32 bytes cryptographically secure random token (256 bits entropy)
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Convert
            .ToBase64String(rawBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        // Secure system TTL policy: link remains valid through reservation end + 24 hours grace.
        // For past bookings, grant 24 hours review window. Max safety cap is 365 days.
        var baselineExpiry = reservation.RequestedEndUtc.AddHours(24);
        var expiresAtUtc = baselineExpiry > nowUtc ? baselineExpiry : nowUtc.AddHours(24);
        if (expiresAtUtc > nowUtc.AddDays(365))
        {
            expiresAtUtc = nowUtc.AddDays(365);
        }

        var canGrantCancel =
            _currentUser.HasPermission("reservations.cancel")
            || _currentUser.HasPermissionForTenant("reservations.cancel", tenantId.Value);
        var allowedActions = canGrantCancel ? "View,Cancel" : "View";

        var access = new GuestReservationAccess
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ReservationId = reservation.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = expiresAtUtc,
            AllowedActions = allowedActions,
        };

        await _accessRepository.AddAsync(access, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Guest access link generated for ReservationId {ReservationId}, TenantId {TenantId} (GuestAccessId {GuestAccessId}).",
            reservation.Id,
            tenantId.Value,
            access.Id
        );

        var clientBaseUrl = _configuration["App:ClientUrl"] ?? "http://localhost:3000";
        // Fragment URL ensures token is NEVER sent in HTTP request path or logged by proxies (Correction 1)
        var link = $"{clientBaseUrl.TrimEnd('/')}/bookings/guest#{rawToken}";

        return Result.Success(new GenerateGuestAccessResponse(link, expiresAtUtc));
    }
}

public sealed class RevokeGuestAccessCommandHandler
    : IRequestHandler<RevokeGuestAccessCommand, Result<bool>>
{
    private readonly IGuestReservationAccessRepository _accessRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILogger<RevokeGuestAccessCommandHandler> _logger;
    private readonly ILocalizer _l;

    public RevokeGuestAccessCommandHandler(
        IGuestReservationAccessRepository accessRepository,
        IReservationRepository reservationRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILogger<RevokeGuestAccessCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _accessRepository = accessRepository;
        _reservationRepository = reservationRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(RevokeGuestAccessCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["auth.tenantContextRequired"]
            );
        }

        var reservationId = _idEncryption.TryDecrypt(request.EncryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var activeAccess = await _accessRepository.GetActiveByReservationIdAsync(
            tenantId.Value,
            reservationId.Value,
            ct
        );
        if (activeAccess is null)
        {
            return Result.Success(true);
        }

        activeAccess.Revoke(request.Reason ?? "Revoked by operator", DateTime.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Guest access revoked for ReservationId {ReservationId} (GuestAccessId {GuestAccessId}).",
            reservationId.Value,
            activeAccess.Id
        );

        return Result.Success(true);
    }
}

public sealed class SendGuestLinkCommandHandler
    : IRequestHandler<SendGuestLinkCommand, Result<SendGuestLinkResponse>>
{
    private readonly ISender _mediator;
    private readonly IReservationRepository _reservationRepository;
    private readonly IPartyReader _partyReader;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<SendGuestLinkCommandHandler> _logger;
    private readonly ILocalizer _l;

    public SendGuestLinkCommandHandler(
        ISender mediator,
        IReservationRepository reservationRepository,
        IPartyReader partyReader,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<SendGuestLinkCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _mediator = mediator;
        _reservationRepository = reservationRepository;
        _partyReader = partyReader;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<SendGuestLinkResponse>> Handle(
        SendGuestLinkCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["auth.tenantContextRequired"]
            );
        }

        var reservationId = _idEncryption.TryDecrypt(request.EncryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.TenantId != tenantId.Value || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        // Generate guest link
        var linkResult = await _mediator.Send(
            new GenerateGuestAccessCommand(request.EncryptedReservationId),
            ct
        );
        if (!linkResult.IsSuccess)
        {
            return Result.Failure<SendGuestLinkResponse>(linkResult.Error);
        }

        var recipientEmail = request.RecipientEmail?.Trim();
        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            return Error.Validation(ErrorCodes.Required, _l["guest.recipientEmailRequired"]);
        }

        var subject = $"Your Reservation Details - {reservation.ReservationNumber}";
        var body =
            $@"Hello,

Here is your secure link to view your reservation {reservation.ReservationNumber}:

{linkResult.Value.GuestAccessLink}

You can view details, schedule instructions, and manage your reservation directly without creating an account.
This link will remain active through {linkResult.Value.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC.

Thank you!";

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Ops)
                .SendEmailAsync(recipientEmail, subject, body, ct);

            _logger.LogInformation(
                "Guest reservation link sent to recipient for ReservationId {ReservationId}.",
                reservation.Id
            );

            return Result.Success(new SendGuestLinkResponse(Sent: true, Recipient: recipientEmail));
        }
        catch (Exception ex)
        {
            // Non-fatal communication failure: must not rollback or fail reservation state (Section 10 & Correction 1)
            _logger.LogWarning(
                ex,
                "Failed to send guest link email for ReservationId {ReservationId}.",
                reservation.Id
            );
            return Result.Success(
                new SendGuestLinkResponse(Sent: false, Recipient: recipientEmail)
            );
        }
    }
}

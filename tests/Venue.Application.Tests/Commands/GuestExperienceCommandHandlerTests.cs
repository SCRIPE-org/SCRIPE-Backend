using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Application.Services;
using Venue.Application.Tests.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Commands;

public sealed class GuestExperienceCommandHandlerTests
{
    private readonly IGuestReservationAccessRepository _accessRepository =
        Substitute.For<IGuestReservationAccessRepository>();
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IFacilityRepository _facilityRepository =
        Substitute.For<IFacilityRepository>();
    private readonly IVenueProfileRepository _venueProfileRepository =
        Substitute.For<IVenueProfileRepository>();
    private readonly IContactReader _contactReader = Substitute.For<IContactReader>();
    private readonly IFinanceReservationSummaryReader _financeReader =
        Substitute.For<IFinanceReservationSummaryReader>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IBookingHoldRepository _holds = Substitute.For<IBookingHoldRepository>();
    private readonly IResourceCapacityBucketRepository _bucketRepository =
        Substitute.For<IResourceCapacityBucketRepository>();
    private readonly ICapacityLedgerEntryRepository _ledgerRepository =
        Substitute.For<ICapacityLedgerEntryRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository =
        Substitute.For<IBookingIdempotencyRecordRepository>();
    private readonly IQuotaCounterService _quota = Substitute.For<IQuotaCounterService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IConfiguration _config = Substitute.For<IConfiguration>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly GuestSessionTokenService _sessionService;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _facilityId = Guid.NewGuid();
    private readonly Guid _venueProfileId = Guid.NewGuid();
    private readonly Guid _accessId = Guid.NewGuid();
    private readonly string _rawToken = "test-token-abcdef1234567890abcdef1234567890";
    private readonly string _tokenHash;

    public GuestExperienceCommandHandlerTests()
    {
        using var sha = SHA256.Create();
        _tokenHash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(_rawToken)));

        _sessionService = new GuestSessionTokenService(_idEncryption);
        _idEncryption
            .EncryptString(Arg.Any<string>())
            .Returns(callInfo => "enc_" + callInfo.Arg<string>());
        _idEncryption
            .DecryptString(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var s = callInfo.Arg<string>();
                return s.StartsWith("enc_") ? s["enc_".Length..] : s;
            });

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(_reservationId);
        _idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(callInfo => callInfo.Arg<Guid>().ToString("N"));

        _featureChecker
            .IsEnabledAsync(_tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(
                _tenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _config["App:BaseUrl"].Returns("https://app.scripe.com");

        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<CancelGuestReservationResponse>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<CancelGuestReservationResponse>>>>()
                    .Invoke(CancellationToken.None)
            );
    }

    private Reservation CreateTestReservation(
        ReservationStatus status = ReservationStatus.Confirmed
    )
    {
        var reservation = new Reservation
        {
            Id = _reservationId,
            TenantId = _tenantId,
            ReservationNumber = "RES-2026-0001",
            ResourceId = _resourceId,
            Quantity = 1,
            RequestedStartUtc = DateTime.UtcNow.AddHours(2),
            RequestedEndUtc = DateTime.UtcNow.AddHours(3),
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            CustomerContactId = Guid.NewGuid(),
            BookerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
        };

        foreach (
            var step in status switch
            {
                ReservationStatus.Draft => Array.Empty<ReservationStatus>(),
                ReservationStatus.Confirmed =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                ],
                ReservationStatus.CheckedIn =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                    ReservationStatus.CheckedIn,
                ],
                ReservationStatus.Completed =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                    ReservationStatus.CheckedIn,
                    ReservationStatus.Completed,
                ],
                ReservationStatus.Cancelled =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                    ReservationStatus.Cancelled,
                ],
                _ => Array.Empty<ReservationStatus>(),
            }
        )
        {
            reservation.TransitionTo(step);
        }

        return reservation;
    }

    private GuestReservationAccess CreateTestAccess(
        bool isRevoked = false,
        DateTime? expiresAt = null
    )
    {
        return new GuestReservationAccess
        {
            Id = _accessId,
            TenantId = _tenantId,
            ReservationId = _reservationId,
            TokenHash = _tokenHash,
            ExpiresAtUtc = expiresAt ?? DateTime.UtcNow.AddHours(24),
            IsRevoked = isRevoked,
            AllowedActions = "view,cancel",
            AccessCount = 0,
        };
    }

    private VenueProfile CreateTestVenueProfile(
        bool enableGuest = true,
        bool exposeCancellation = true
    )
    {
        return new VenueProfile
        {
            Id = _venueProfileId,
            TenantId = _tenantId,
            Code = "MAIN",
            Name = "Main Venue",
            EnableGuestExperience = enableGuest,
            ExposeCancellationToGuests = exposeCancellation,
        };
    }

    private static string GuestCancellationFingerprint(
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

    [Fact]
    public async Task ExchangeGuestSession_ShouldSucceed_AndReturnSession_WhenTokenIsValid()
    {
        var reservation = CreateTestReservation();
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile();
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };

        _accessRepository
            .GetByTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);
        _financeReader
            .GetSummaryByReservationIdAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<FinanceReservationSummary?>(
                    new FinanceReservationSummary(
                        _reservationId,
                        "INV-001",
                        "USD",
                        100m,
                        100m,
                        0m,
                        "Paid"
                    )
                )
            );
        _contactReader
            .GetByIdAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(Guid.NewGuid(), _tenantId, "John Doe")));

        var logger = Substitute.For<ILogger<ExchangeGuestSessionCommandHandler>>();
        var handler = new ExchangeGuestSessionCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            _financeReader,
            _featureChecker,
            _sessionService,
            _unitOfWork,
            logger,
            _l
        );

        var result = await handler.Handle(
            new ExchangeGuestSessionCommand(_rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.GuestSessionToken.Should().NotBeNullOrWhiteSpace();
        result.Value.Reservation.ReservationNumber.Should().Be("RES-2026-0001");
        result.Value.Reservation.VenueName.Should().Be("Main Venue");
        result.Value.Reservation.CanCancel.Should().BeTrue();

        access.AccessCount.Should().Be(1);
        access.LastAccessedAtUtc.Should().NotBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExchangeGuestSession_ShouldFail_WhenTokenIsExpired()
    {
        var expiredAccess = CreateTestAccess(expiresAt: DateTime.UtcNow.AddHours(-1));
        _accessRepository
            .GetByTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(expiredAccess);

        var logger = Substitute.For<ILogger<ExchangeGuestSessionCommandHandler>>();
        var handler = new ExchangeGuestSessionCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            _financeReader,
            _featureChecker,
            _sessionService,
            _unitOfWork,
            logger,
            _l
        );

        var result = await handler.Handle(
            new ExchangeGuestSessionCommand(_rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ExchangeGuestSession_ShouldFail_WhenTokenIsRevoked()
    {
        var revokedAccess = CreateTestAccess(isRevoked: true);
        _accessRepository
            .GetByTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(revokedAccess);

        var logger = Substitute.For<ILogger<ExchangeGuestSessionCommandHandler>>();
        var handler = new ExchangeGuestSessionCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            _financeReader,
            _featureChecker,
            _sessionService,
            _unitOfWork,
            logger,
            _l
        );

        var result = await handler.Handle(
            new ExchangeGuestSessionCommand(_rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ExchangeGuestSession_ShouldFail_WhenVenueProfileDisablesGuestExperience()
    {
        var reservation = CreateTestReservation();
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile(enableGuest: false);
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };

        _accessRepository
            .GetByTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        var logger = Substitute.For<ILogger<ExchangeGuestSessionCommandHandler>>();
        var handler = new ExchangeGuestSessionCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            _financeReader,
            _featureChecker,
            _sessionService,
            _unitOfWork,
            logger,
            _l
        );

        var result = await handler.Handle(
            new ExchangeGuestSessionCommand(_rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task CancelGuestReservation_ShouldSucceed_WhenPermittedByChannelAndAuthoritativeBookingPolicy()
    {
        var reservation = CreateTestReservation(ReservationStatus.Confirmed);
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile(exposeCancellation: true);
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.Cancelled,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        _bucketRepository
            .GetExistingAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ResourceCapacityBucket
                {
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    ConsumedQuantity = 1,
                    Version = 0,
                }
            );
        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                0,
                0,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        _idempotencyRepository
            .GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null);

        var sessionData = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );

        var logger = Substitute.For<ILogger<CancelGuestReservationCommandHandler>>();
        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            logger,
            _l,
            _featureChecker
        );

        var command = new CancelGuestReservationCommand(
            sessionData,
            "Guest emergency",
            "idem-cancel-1"
        );
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ReservationNumber.Should().Be("RES-2026-0001");
        result.Value.Status.Should().Be(ReservationStatus.Cancelled.ToString());

        // Verify actor semantics in status history: ActorId is strictly null (reserved for Identity staff),
        // ActorType is "Guest", and GuestAccessId points to the guest access record
        await _historyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(h =>
                    h.ReservationId == _reservationId
                    && h.ActorId == null
                    && h.ActorType == "Guest"
                    && h.GuestAccessId == _accessId
                    && h.FromStatus == ReservationStatus.Confirmed
                    && h.ToStatus == ReservationStatus.Cancelled
                    && h.Reason != null
                    && h.Reason.Contains("[Guest Portal]")
                ),
                Arg.Any<CancellationToken>()
            );

        await _ledgerRepository
            .Received()
            .AddAsync(
                Arg.Is<CapacityLedgerEntry>(entry =>
                    entry.TenantId == _tenantId
                    && entry.ReservationId == _reservationId
                    && entry.DeltaQuantity == -1
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork
            .Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<CancelGuestReservationResponse>>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("Guest emergency", " Guest emergency ", true)]
    [InlineData("Guest emergency", "Different reason", false)]
    public async Task CancelGuestReservation_ReplayRequiresSameEffectivePayload(
        string originalReason,
        string replayReason,
        bool shouldReplay
    )
    {
        var reservation = CreateTestReservation(ReservationStatus.Cancelled);
        var access = CreateTestAccess();
        var session = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );
        var storedResult = Result.Success(
            new CancelGuestReservationResponse(
                reservation.ReservationNumber,
                ReservationStatus.Cancelled.ToString()
            )
        );
        var receipt = new BookingIdempotencyRecord
        {
            TenantId = _tenantId,
            OperationName = "Venue.GuestCancelReservation",
            Key = "idem-cancel-replay",
            IsSuccess = true,
            ValueJson = JsonSerializer.Serialize(
                new
                {
                    RequestFingerprint = GuestCancellationFingerprint(
                        _tenantId,
                        _reservationId,
                        originalReason.Trim()
                    ),
                    Response = storedResult.Value,
                }
            ),
            ValueTypeName = "Venue.GuestCancelReservation.Receipt.v1",
        };

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _idempotencyRepository
            .GetAsync(
                "Venue.GuestCancelReservation",
                "idem-cancel-replay",
                Arg.Any<CancellationToken>()
            )
            .Returns(receipt);

        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            Substitute.For<ILogger<CancelGuestReservationCommandHandler>>(),
            _l,
            _featureChecker
        );

        var result = await handler.Handle(
            new CancelGuestReservationCommand(session, replayReason, "idem-cancel-replay"),
            CancellationToken.None
        );

        result.IsSuccess.Should().Be(shouldReplay);
        if (!shouldReplay)
        {
            result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }

        await _unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<CancelGuestReservationResponse>>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CancelGuestReservation_ShouldNotWriteLedger_WhenCapacityBucketCompareAndSwapFails()
    {
        var reservation = CreateTestReservation(ReservationStatus.Confirmed);
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile(exposeCancellation: true);
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.Cancelled,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _bucketRepository
            .GetExistingAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ResourceCapacityBucket
                {
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    ConsumedQuantity = 1,
                    Version = 3,
                }
            );
        _bucketRepository
            .TryApplyDeltaAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                0,
                3,
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _idempotencyRepository
            .GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null);

        var session = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );
        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            Substitute.For<ILogger<CancelGuestReservationCommandHandler>>(),
            _l,
            _featureChecker
        );

        var result = await handler.Handle(
            new CancelGuestReservationCommand(session, "Guest request", "idem-capacity-race"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelGuestReservation_ShouldBeRejected_WhenVenueDisablesGuestCancellation()
    {
        var reservation = CreateTestReservation(ReservationStatus.Confirmed);
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile(exposeCancellation: false); // Channel disabled
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        var sessionData = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );

        var logger = Substitute.For<ILogger<CancelGuestReservationCommandHandler>>();
        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            logger,
            _l,
            _featureChecker
        );

        var command = new CancelGuestReservationCommand(
            sessionData,
            "Change of plans",
            "idem-cancel-2"
        );
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task CancelGuestReservation_ShouldBeRejected_WhenAuthoritativeBookingPolicyRejectsTransition()
    {
        // Completed cannot transition to Cancelled in authoritative booking domain
        var reservation = CreateTestReservation(ReservationStatus.Completed);
        var access = CreateTestAccess();
        var venueProfile = CreateTestVenueProfile(exposeCancellation: true);
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        var sessionData = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );

        var logger = Substitute.For<ILogger<CancelGuestReservationCommandHandler>>();
        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            logger,
            _l,
            _featureChecker
        );

        var command = new CancelGuestReservationCommand(
            sessionData,
            "Guest request",
            "idem-cancel-3"
        );
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task GenerateGuestAccess_ShouldReturnLink_WithFragmentFormat()
    {
        var reservation = CreateTestReservation();
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile();

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court",
                        true,
                        true,
                        1,
                        _facilityId,
                        Guid.NewGuid()
                    )
                )
            );
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var command = new GenerateGuestAccessCommand(_reservationId.ToString("N"));
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        // Mandatory Correction 1: URL must use fragment format /bookings/guest#<token>
        result.Value.GuestAccessLink.Should().Contain("/bookings/guest#");
        result.Value.GuestAccessLink.Should().NotContain("/bookings/guest/");

        await _accessRepository
            .Received(1)
            .AddAsync(Arg.Any<GuestReservationAccess>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendGuestLink_ShouldSucceedEvenIfEmailFails_NonFatalCommunication()
    {
        var reservation = CreateTestReservation();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
        };

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        // Force email throw
        _emailSender
            .ForRole(Arg.Any<Core.Domain.Enums.EmailSenderRole>())
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task>(_ => throw new InvalidOperationException("SMTP connection refused"));

        var fakeSender = new FakeSender();
        fakeSender.RespondWith<GenerateGuestAccessCommand, Result<GenerateGuestAccessResponse>>(
            Result.Success(
                new GenerateGuestAccessResponse(
                    "https://app.scripe.com/bookings/guest#test",
                    DateTime.UtcNow.AddDays(1)
                )
            )
        );

        var logger = Substitute.For<ILogger<SendGuestLinkCommandHandler>>();
        var handler = new SendGuestLinkCommandHandler(
            fakeSender,
            _reservationRepository,
            _resourceRepository,
            VenueOperationalScopeGuardTestDouble.Allow(),
            _contactReader,
            _emailSender,
            currentUser,
            _idEncryption,
            logger,
            _l
        );

        var command = new SendGuestLinkCommand(_reservationId.ToString("N"), "guest@example.com");
        var result = await handler.Handle(command, CancellationToken.None);

        // Result should succeed with Sent=false (Non-fatal failure, no exception thrown)
        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeFalse();
        result.Value.Recipient.Should().Be("guest@example.com");

        var sentCommand = fakeSender.AssertSingleRequest<GenerateGuestAccessCommand>();
        sentCommand.Should().NotBeNull();
        sentCommand.EncryptedReservationId.Should().Be(_reservationId.ToString("N"));
    }

    [Fact]
    public async Task RevokeGuestAccess_ShouldSetRevokedFlag_AndCommit()
    {
        var reservation = CreateTestReservation();
        var access = CreateTestAccess();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
        };

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _accessRepository
            .GetActiveByReservationIdAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(access);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var logger = Substitute.For<ILogger<RevokeGuestAccessCommandHandler>>();
        var handler = new RevokeGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            VenueOperationalScopeGuardTestDouble.Allow(),
            currentUser,
            _idEncryption,
            _unitOfWork,
            logger,
            _l
        );

        var command = new RevokeGuestAccessCommand(
            _reservationId.ToString("N"),
            "Operator cancelled booking"
        );
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        access.IsRevoked.Should().BeTrue();
        access.RevokedReason.Should().Be("Operator cancelled booking");
        access.RevokedAtUtc.Should().NotBeNull();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, 4, 28)] // Today booking (+4 hours): expires at +28 hours (RequestedEnd + 24h)
    [InlineData(3, 2, 98)] // In 3 days (3*24 + 2 + 24 = 98h total): expires at RequestedEnd + 24h
    [InlineData(14, 2, 362)] // In 14 days (14*24 + 2 + 24 = 362h total): expires at RequestedEnd + 24h
    [InlineData(30, 2, 746)] // In 30 days (30*24 + 2 + 24 = 746h total): expires at RequestedEnd + 24h
    public async Task GenerateGuestAccess_ShouldSetExpiryToRequestedEndPlus24Hours_ForFutureReservations(
        int daysAhead,
        int durationHours,
        int expectedExpiryHoursFromNow
    )
    {
        var now = DateTime.UtcNow;
        var reservation = CreateTestReservation();
        reservation.RequestedStartUtc = now.AddDays(daysAhead);
        reservation.RequestedEndUtc = reservation.RequestedStartUtc.AddHours(durationHours);

        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = Guid.NewGuid(),
        };
        var profile = new FacilityResourceProfileSummary(
            resource.FacilityResourceProfileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(
                _tenantId,
                resource.FacilityResourceProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        GuestReservationAccess? capturedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => capturedAccess = a),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var command = new GenerateGuestAccessCommand(_reservationId.ToString("N"));
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedAccess.Should().NotBeNull();
        // Allow a slight delta of a few seconds for test execution
        var diff = capturedAccess!.ExpiresAtUtc - now.AddHours(expectedExpiryHoursFromNow);
        Math.Abs(diff.TotalMinutes).Should().BeLessThan(2);
    }

    [Fact]
    public async Task GenerateGuestAccess_ShouldCapLifetimeAt365Days_ForFarFutureReservations()
    {
        var now = DateTime.UtcNow;
        var reservation = CreateTestReservation();
        reservation.RequestedStartUtc = now.AddDays(500);
        reservation.RequestedEndUtc = reservation.RequestedStartUtc.AddHours(2);

        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = Guid.NewGuid(),
        };
        var profile = new FacilityResourceProfileSummary(
            resource.FacilityResourceProfileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(
                _tenantId,
                resource.FacilityResourceProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        GuestReservationAccess? capturedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => capturedAccess = a),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var result = await handler.Handle(
            new GenerateGuestAccessCommand(_reservationId.ToString("N")),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedAccess.Should().NotBeNull();
        // Should cap at 365 days
        var diff = capturedAccess!.ExpiresAtUtc - now.AddDays(365);
        Math.Abs(diff.TotalMinutes).Should().BeLessThan(2);
    }

    [Fact]
    public async Task GenerateGuestAccess_ShouldGrant24HourReviewWindow_ForHistoricalCompletedReservations()
    {
        var now = DateTime.UtcNow;
        var reservation = CreateTestReservation();
        reservation.RequestedStartUtc = now.AddDays(-10);
        reservation.RequestedEndUtc = reservation.RequestedStartUtc.AddHours(2);

        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = Guid.NewGuid(),
        };
        var profile = new FacilityResourceProfileSummary(
            resource.FacilityResourceProfileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(
                _tenantId,
                resource.FacilityResourceProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        GuestReservationAccess? capturedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => capturedAccess = a),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var result = await handler.Handle(
            new GenerateGuestAccessCommand(_reservationId.ToString("N")),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedAccess.Should().NotBeNull();
        // Should grant now + 24 hours
        var diff = capturedAccess!.ExpiresAtUtc - now.AddHours(24);
        Math.Abs(diff.TotalMinutes).Should().BeLessThan(2);
    }

    [Fact]
    public void VenueProfile_OperationalDefault_MustBeDisabled()
    {
        var newProfile = new VenueProfile();
        newProfile.EnableGuestExperience.Should().BeFalse();
        newProfile.ExposeCancellationToGuests.Should().BeFalse();
    }

    [Fact]
    public async Task GenerateGuestAccess_WhenOperatorLacksCancelPermission_EmitsViewOnlyCredential()
    {
        var reservation = CreateTestReservation();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = Guid.NewGuid(),
        };
        var profile = new FacilityResourceProfileSummary(
            resource.FacilityResourceProfileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(
                _tenantId,
                resource.FacilityResourceProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        GuestReservationAccess? capturedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => capturedAccess = a),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);
        currentUser.HasPermission("reservations.cancel").Returns(false);
        currentUser.HasPermissionForTenant("reservations.cancel", _tenantId).Returns(false);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var result = await handler.Handle(
            new GenerateGuestAccessCommand(_reservationId.ToString("N")),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedAccess.Should().NotBeNull();
        capturedAccess!.AllowedActions.Should().Be("View");
        capturedAccess.CanPerform("View").Should().BeTrue();
        capturedAccess.CanPerform("Cancel").Should().BeFalse();
    }

    [Fact]
    public async Task GenerateGuestAccess_WhenOperatorHasCancelPermission_EmitsViewAndCancelCredential()
    {
        var reservation = CreateTestReservation();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = Guid.NewGuid(),
        };
        var profile = new FacilityResourceProfileSummary(
            resource.FacilityResourceProfileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(
                _tenantId,
                resource.FacilityResourceProfileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);

        GuestReservationAccess? capturedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => capturedAccess = a),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(_tenantId);
        currentUser.HasPermission("reservations.cancel").Returns(true);

        var logger = Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>();
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            currentUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            logger,
            _l
        );

        var result = await handler.Handle(
            new GenerateGuestAccessCommand(_reservationId.ToString("N")),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedAccess.Should().NotBeNull();
        capturedAccess!.AllowedActions.Should().Be("View,Cancel");
        capturedAccess.CanPerform("View").Should().BeTrue();
        capturedAccess.CanPerform("Cancel").Should().BeTrue();
    }

    [Fact]
    public async Task CancelGuestReservation_WhenCredentialRestrictedToView_ReturnsForbidden()
    {
        var session = new GuestSessionData(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(1)
        );
        var access = CreateTestAccess();
        access.AllowedActions = "View"; // View only!

        _accessRepository.GetByIdAsync(_accessId, Arg.Any<CancellationToken>()).Returns(access);

        var logger = Substitute.For<ILogger<CancelGuestReservationCommandHandler>>();
        var handler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            logger,
            _l,
            _featureChecker
        );

        var command = new CancelGuestReservationCommand(
            session,
            "Customer changed plans",
            "IDEMP-123"
        );
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task ViewOnlyGuestCredential_FullLifecycle_AllowsViewAndRejectsCancelWithForbidden()
    {
        var reservation = CreateTestReservation(ReservationStatus.Confirmed);
        var profileId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Court 1",
            FacilityResourceProfileId = profileId,
        };
        var profile = new FacilityResourceProfileSummary(
            profileId,
            _tenantId,
            "Court",
            true,
            true,
            1,
            _facilityId,
            Guid.NewGuid()
        );
        var facility = new Facility
        {
            Id = _facilityId,
            TenantId = _tenantId,
            Name = "Main Hall",
            VenueProfileId = _venueProfileId,
        };
        var venueProfile = CreateTestVenueProfile(enableGuest: true, exposeCancellation: true);

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(profile));
        _facilityRepository
            .GetByIdAsync(_facilityId, Arg.Any<CancellationToken>())
            .Returns(facility);
        _venueProfileRepository
            .GetByIdAsync(_venueProfileId, Arg.Any<CancellationToken>())
            .Returns(venueProfile);
        _contactReader
            .GetByIdAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(Guid.NewGuid(), _tenantId, "Guest Viewer")));
        _financeReader
            .GetSummaryByReservationIdAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<FinanceReservationSummary?>(null));

        GuestReservationAccess? storedAccess = null;
        await _accessRepository.AddAsync(
            Arg.Do<GuestReservationAccess>(a => storedAccess = a),
            Arg.Any<CancellationToken>()
        );
        _accessRepository
            .GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                storedAccess is not null && storedAccess.TokenHash == call.Arg<string>()
                    ? storedAccess
                    : null
            );
        _accessRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                storedAccess is not null && storedAccess.Id == call.Arg<Guid>()
                    ? storedAccess
                    : null
            );

        // Step A: Operator with reservations.view and WITHOUT reservations.cancel generates guest access
        var operatorUser = Substitute.For<ICurrentUser>();
        operatorUser.EffectiveTenantId.Returns(_tenantId);
        operatorUser.HasPermission("reservations.view").Returns(true);
        operatorUser.HasPermission("reservations.cancel").Returns(false);
        operatorUser.HasPermissionForTenant("reservations.cancel", _tenantId).Returns(false);

        var generateHandler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            operatorUser,
            _idEncryption,
            _config,
            _unitOfWork,
            VenueOperationalScopeGuardTestDouble.Allow(),
            Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>(),
            _l
        );

        var generateResult = await generateHandler.Handle(
            new GenerateGuestAccessCommand(_reservationId.ToString("N")),
            CancellationToken.None
        );
        generateResult.IsSuccess.Should().BeTrue();
        storedAccess.Should().NotBeNull();
        storedAccess!.AllowedActions.Should().Be("View");
        storedAccess.CanPerform("View").Should().BeTrue();
        storedAccess.CanPerform("Cancel").Should().BeFalse();

        var fragmentIndex = generateResult.Value.GuestAccessLink.IndexOf('#');
        fragmentIndex.Should().BeGreaterThan(0);
        var issuedRawToken = generateResult.Value.GuestAccessLink[(fragmentIndex + 1)..];
        issuedRawToken.Should().NotBeNullOrWhiteSpace();

        // Step B: Guest exchanges credential and views reservation -> both succeed with CanCancel == false and AllowedActions == ["View"]
        var exchangeHandler = new ExchangeGuestSessionCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            _financeReader,
            _featureChecker,
            _sessionService,
            _unitOfWork,
            Substitute.For<ILogger<ExchangeGuestSessionCommandHandler>>(),
            _l
        );

        var exchangeResult = await exchangeHandler.Handle(
            new ExchangeGuestSessionCommand(issuedRawToken),
            CancellationToken.None
        );
        exchangeResult.IsSuccess.Should().BeTrue();
        exchangeResult.Value.Reservation.CanCancel.Should().BeFalse();
        exchangeResult.Value.Reservation.AllowedActions.Should().BeEquivalentTo(["View"]);

        var sessionData = _sessionService.TryValidateSessionToken(
            exchangeResult.Value.GuestSessionToken,
            DateTime.UtcNow
        );
        sessionData.Should().NotBeNull();

        var viewHandler = new GetGuestReservationViewQueryHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _contactReader,
            Substitute.For<ILogger<GetGuestReservationViewQueryHandler>>(),
            _l,
            _financeReader,
            featureChecker: _featureChecker
        );

        var viewResult = await viewHandler.Handle(
            new GetGuestReservationViewQuery(sessionData!),
            CancellationToken.None
        );
        viewResult.IsSuccess.Should().BeTrue();
        viewResult.Value.ReservationNumber.Should().Be("RES-2026-0001");
        viewResult.Value.CanCancel.Should().BeFalse();
        viewResult.Value.AllowedActions.Should().BeEquivalentTo(["View"]);

        // Step C: Guest attempts to cancel using the same credential/session -> returns ErrorType.Forbidden (403 Forbidden)
        var cancelHandler = new CancelGuestReservationCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _holds,
            _historyRepository,
            _ledgerRepository,
            _bucketRepository,
            _idempotencyRepository,
            _quota,
            _unitOfWork,
            Substitute.For<ILogger<CancelGuestReservationCommandHandler>>(),
            _l,
            _featureChecker
        );

        var cancelResult = await cancelHandler.Handle(
            new CancelGuestReservationCommand(
                sessionData!,
                "Attempted unauthorized cancel",
                "idem-viewonly-cancel"
            ),
            CancellationToken.None
        );

        cancelResult.IsSuccess.Should().BeFalse();
        cancelResult.Error.Type.Should().Be(ErrorType.Forbidden);
        cancelResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Step D: Reservation status in repository remains unchanged (Confirmed)
        reservation.Status.Should().Be(ReservationStatus.Confirmed);
        await _reservationRepository
            .DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );

        // Step E: If AllowedActions is stripped of "View", both view query and session exchange reject access
        storedAccess.AllowedActions = string.Empty;
        var strippedViewResult = await viewHandler.Handle(
            new GetGuestReservationViewQuery(sessionData!),
            CancellationToken.None
        );
        strippedViewResult.IsSuccess.Should().BeFalse();
        strippedViewResult.Error.Code.Should().Be(ErrorCodes.NotFound);

        var strippedExchangeResult = await exchangeHandler.Handle(
            new ExchangeGuestSessionCommand(issuedRawToken),
            CancellationToken.None
        );
        strippedExchangeResult.IsSuccess.Should().BeFalse();
        strippedExchangeResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}

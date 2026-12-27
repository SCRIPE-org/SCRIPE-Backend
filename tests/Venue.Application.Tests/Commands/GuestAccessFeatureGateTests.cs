using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// Regression tests verifying Venue entitlement gates across guest access commands and
/// the token-authenticated guest reservation view query handler.
/// </summary>
public sealed class GuestAccessFeatureGateTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GenerateGuestAccessCommand_FeatureCheckBehavior_EnforcesVenueEnabled(
        bool venueEnabled
    )
    {
        var tenantId = Guid.NewGuid();
        var (currentUser, featureChecker, localizer) = CreateBehaviorDependencies(
            tenantId,
            venueEnabled
        );

        var behavior = new FeatureCheckBehavior<
            GenerateGuestAccessCommand,
            Result<GenerateGuestAccessResponse>
        >(featureChecker, currentUser, localizer);

        var handlerInvoked = false;
        RequestHandlerDelegate<Result<GenerateGuestAccessResponse>> next = () =>
        {
            handlerInvoked = true;
            return Task.FromResult(
                Result.Success(
                    new GenerateGuestAccessResponse(
                        "https://app.example/guest#token",
                        DateTime.UtcNow.AddDays(1)
                    )
                )
            );
        };

        var result = await behavior.Handle(
            new GenerateGuestAccessCommand("enc-res"),
            next,
            CancellationToken.None
        );

        result.IsSuccess.Should().Be(venueEnabled);
        handlerInvoked.Should().Be(venueEnabled);
        if (!venueEnabled)
        {
            result.Error.Type.Should().Be(ErrorType.Forbidden);
        }

        await featureChecker
            .Received(1)
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendGuestLinkCommand_FeatureCheckBehavior_EnforcesVenueEnabled(
        bool venueEnabled
    )
    {
        var tenantId = Guid.NewGuid();
        var (currentUser, featureChecker, localizer) = CreateBehaviorDependencies(
            tenantId,
            venueEnabled
        );

        var behavior = new FeatureCheckBehavior<
            SendGuestLinkCommand,
            Result<SendGuestLinkResponse>
        >(featureChecker, currentUser, localizer);

        var handlerInvoked = false;
        RequestHandlerDelegate<Result<SendGuestLinkResponse>> next = () =>
        {
            handlerInvoked = true;
            return Task.FromResult(
                Result.Success(new SendGuestLinkResponse(true, "guest@example.com"))
            );
        };

        var result = await behavior.Handle(
            new SendGuestLinkCommand("enc-res", "guest@example.com"),
            next,
            CancellationToken.None
        );

        result.IsSuccess.Should().Be(venueEnabled);
        handlerInvoked.Should().Be(venueEnabled);
        if (!venueEnabled)
        {
            result.Error.Type.Should().Be(ErrorType.Forbidden);
        }

        await featureChecker
            .Received(1)
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RevokeGuestAccessCommand_RemainsExemptFromFeatureGateForSecurityCleanup()
    {
        typeof(IRequireFeature)
            .IsAssignableFrom(typeof(RevokeGuestAccessCommand))
            .Should()
            .BeFalse(
                "commercial downgrade must not block operator revocation of active guest credentials"
            );

        var tenantId = Guid.NewGuid();
        var (currentUser, featureChecker, localizer) = CreateBehaviorDependencies(
            tenantId,
            venueEnabled: false
        );

        var behavior = new FeatureCheckBehavior<RevokeGuestAccessCommand, Result<bool>>(
            featureChecker,
            currentUser,
            localizer
        );

        var handlerInvoked = false;
        RequestHandlerDelegate<Result<bool>> next = () =>
        {
            handlerInvoked = true;
            return Task.FromResult(Result.Success(true));
        };

        var result = await behavior.Handle(
            new RevokeGuestAccessCommand("enc-res", "Revoke test"),
            next,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        handlerInvoked.Should().BeTrue();
        await featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task ExchangeGuestSession_WhenRequiredFeatureDisabled_ReturnsNotFound(
        bool venueEnabled,
        bool guestExperienceEnabled
    )
    {
        var fixture = new GuestViewFixture();
        const string rawToken = "exchange-raw-token";
        var tokenHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawToken)
            )
        );
        var access = new GuestReservationAccess
        {
            Id = fixture.AccessId,
            TenantId = fixture.TenantId,
            ReservationId = fixture.ReservationId,
            TokenHash = tokenHash,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(2),
            AllowedActions = "View",
        };
        fixture
            .AccessRepository.GetByTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(access);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(venueEnabled);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(guestExperienceEnabled);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        var handler = new ExchangeGuestSessionCommandHandler(
            fixture.AccessRepository,
            fixture.ReservationRepository,
            fixture.ResourceRepository,
            fixture.ProfileReader,
            fixture.FacilityRepository,
            fixture.VenueProfileRepository,
            fixture.ContactReader,
            Substitute.For<IFinanceReservationSummaryReader>(),
            fixture.FeatureChecker,
            new GuestSessionTokenService(idEncryption),
            Substitute.For<IVenueUnitOfWork>(),
            NullLogger<ExchangeGuestSessionCommandHandler>.Instance,
            fixture.Localizer
        );

        var result = await handler.Handle(
            new ExchangeGuestSessionCommand(rawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await fixture
            .ReservationRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task CancelGuestReservation_WhenRequiredFeatureDisabled_ReturnsForbidden(
        bool venueEnabled,
        bool guestExperienceEnabled
    )
    {
        // Grant Cancel so this test strictly proves the entitlement gate (not CanPerform("Cancel")) rejects the call.
        var fixture = new GuestViewFixture(allowedActions: "View,Cancel");
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(venueEnabled);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(guestExperienceEnabled);

        var handler = fixture.CreateCancelHandler(fixture.FeatureChecker);

        var result = await handler.Handle(
            new CancelGuestReservationCommand(fixture.Session, "Guest request", "idem-cancel-gate"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Be("FEATURE_NOT_LICENSED");
        await fixture
            .ReservationRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelGuestReservation_WhenFeatureCheckerMissing_FailsClosedWithForbidden()
    {
        // Grant Cancel so this test strictly proves the missing IFeatureChecker guard rejects the call.
        var fixture = new GuestViewFixture(allowedActions: "View,Cancel");
        var handler = fixture.CreateCancelHandler(featureChecker: null);

        var result = await handler.Handle(
            new CancelGuestReservationCommand(fixture.Session, "Guest request", "idem-cancel-null"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Be("FEATURE_NOT_LICENSED");
        await fixture
            .ReservationRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelGuestReservation_WhenSessionInvalidAndFeaturesDisabled_StillReturnsNotFound()
    {
        var fixture = new GuestViewFixture();
        fixture
            .AccessRepository.GetByIdAsync(
                fixture.Session.GuestAccessId,
                Arg.Any<CancellationToken>()
            )
            .Returns((GuestReservationAccess?)null);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = fixture.CreateCancelHandler(fixture.FeatureChecker);

        var result = await handler.Handle(
            new CancelGuestReservationCommand(fixture.Session, "Guest request", "idem-cancel-inv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await fixture
            .FeatureChecker.DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task GetGuestReservationView_WhenRequiredFeatureDisabled_ReturnsForbidden(
        bool venueEnabled,
        bool guestExperienceEnabled
    )
    {
        var fixture = new GuestViewFixture();
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(venueEnabled);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(guestExperienceEnabled);

        var handler = fixture.CreateHandler(fixture.FeatureChecker);

        var result = await handler.Handle(
            new GetGuestReservationViewQuery(fixture.Session),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await fixture
            .ReservationRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetGuestReservationView_WhenFeatureCheckerMissing_FailsClosedWithForbidden()
    {
        var fixture = new GuestViewFixture();
        var handler = fixture.CreateHandler(featureChecker: null);

        var result = await handler.Handle(
            new GetGuestReservationViewQuery(fixture.Session),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await fixture
            .ReservationRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetGuestReservationView_WhenSessionInvalidAndFeaturesDisabled_StillReturnsNotFound()
    {
        var fixture = new GuestViewFixture();
        fixture
            .AccessRepository.GetByIdAsync(
                fixture.Session.GuestAccessId,
                Arg.Any<CancellationToken>()
            )
            .Returns((GuestReservationAccess?)null);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = fixture.CreateHandler(fixture.FeatureChecker);

        var result = await handler.Handle(
            new GetGuestReservationViewQuery(fixture.Session),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await fixture
            .FeatureChecker.DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetGuestReservationView_WhenBothFeaturesEnabled_ReturnsReservationView()
    {
        var fixture = new GuestViewFixture();
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        fixture
            .FeatureChecker.IsEnabledAsync(
                fixture.TenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = fixture.CreateHandler(fixture.FeatureChecker);

        var result = await handler.Handle(
            new GetGuestReservationViewQuery(fixture.Session),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ReservationNumber.Should().Be("RES-GATE-001");
    }

    private static (
        ICurrentUser CurrentUser,
        IFeatureChecker FeatureChecker,
        ILocalizer Localizer
    ) CreateBehaviorDependencies(Guid tenantId, bool venueEnabled)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(venueEnabled);

        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature unavailable");

        return (currentUser, featureChecker, localizer);
    }

    private sealed class GuestViewFixture
    {
        public Guid TenantId { get; } = Guid.NewGuid();
        public Guid AccessId { get; } = Guid.NewGuid();
        public Guid ReservationId { get; } = Guid.NewGuid();
        public Guid ResourceId { get; } = Guid.NewGuid();
        public Guid ProfileId { get; } = Guid.NewGuid();
        public Guid FacilityId { get; } = Guid.NewGuid();
        public Guid VenueProfileId { get; } = Guid.NewGuid();
        public Guid ContactId { get; } = Guid.NewGuid();
        public GuestSessionData Session { get; }

        public IGuestReservationAccessRepository AccessRepository { get; } =
            Substitute.For<IGuestReservationAccessRepository>();
        public IReservationRepository ReservationRepository { get; } =
            Substitute.For<IReservationRepository>();
        public ISchedulableResourceRepository ResourceRepository { get; } =
            Substitute.For<ISchedulableResourceRepository>();
        public IFacilityResourceProfileReader ProfileReader { get; } =
            Substitute.For<IFacilityResourceProfileReader>();
        public IFacilityRepository FacilityRepository { get; } =
            Substitute.For<IFacilityRepository>();
        public IVenueProfileRepository VenueProfileRepository { get; } =
            Substitute.For<IVenueProfileRepository>();
        public IContactReader ContactReader { get; } = Substitute.For<IContactReader>();
        public IFeatureChecker FeatureChecker { get; } = Substitute.For<IFeatureChecker>();
        public ILocalizer Localizer { get; } = Substitute.For<ILocalizer>();

        public GuestViewFixture(string allowedActions = "View")
        {
            var expiresAtUtc = DateTime.UtcNow.AddHours(2);
            Session = new GuestSessionData(AccessId, TenantId, ReservationId, expiresAtUtc);

            Localizer[Arg.Any<string>()].Returns("localized");
            Localizer["guest.featureNotLicensed"].Returns("FEATURE_NOT_LICENSED");
            Localizer["guest.cancellationDisabled"].Returns("CANCELLATION_DISABLED");
            Localizer.NotFound(Arg.Any<string>()).Returns("not found");

            var access = new GuestReservationAccess
            {
                Id = AccessId,
                TenantId = TenantId,
                ReservationId = ReservationId,
                TokenHash = "HASH-GATE-001",
                ExpiresAtUtc = expiresAtUtc,
                AllowedActions = allowedActions,
            };
            AccessRepository.GetByIdAsync(AccessId, Arg.Any<CancellationToken>()).Returns(access);

            var reservation = new Reservation
            {
                Id = ReservationId,
                TenantId = TenantId,
                ResourceId = ResourceId,
                CustomerContactId = ContactId,
                ReservationNumber = "RES-GATE-001",
                RequestedStartUtc = DateTime.UtcNow.AddDays(1),
                RequestedEndUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
            };
            reservation.TransitionTo(ReservationStatus.Held);
            reservation.TransitionTo(ReservationStatus.Confirmed);
            ReservationRepository
                .GetByIdAsync(ReservationId, Arg.Any<CancellationToken>())
                .Returns(reservation);

            var resource = new SchedulableResource
            {
                Id = ResourceId,
                TenantId = TenantId,
                Name = "Court 1",
                FacilityResourceProfileId = ProfileId,
            };
            ResourceRepository
                .GetByIdAsync(ResourceId, Arg.Any<CancellationToken>())
                .Returns(resource);

            ProfileReader
                .GetByIdAsync(TenantId, ProfileId, Arg.Any<CancellationToken>())
                .Returns(
                    Result.Success(
                        new FacilityResourceProfileSummary(
                            ProfileId,
                            TenantId,
                            "Court",
                            true,
                            true,
                            1,
                            FacilityId,
                            Guid.NewGuid()
                        )
                    )
                );

            FacilityRepository
                .GetByIdAsync(FacilityId, Arg.Any<CancellationToken>())
                .Returns(
                    new Facility
                    {
                        Id = FacilityId,
                        TenantId = TenantId,
                        VenueProfileId = VenueProfileId,
                        Name = "Main Hall",
                    }
                );

            VenueProfileRepository
                .GetByIdAsync(VenueProfileId, Arg.Any<CancellationToken>())
                .Returns(
                    new VenueProfile
                    {
                        Id = VenueProfileId,
                        TenantId = TenantId,
                        Name = "Main Venue",
                        EnableGuestExperience = true,
                    }
                );

            ContactReader
                .GetByIdAsync(TenantId, ContactId, Arg.Any<CancellationToken>())
                .Returns(Result.Success(new ContactSummary(ContactId, TenantId, "Guest User")));
        }

        public GetGuestReservationViewQueryHandler CreateHandler(IFeatureChecker? featureChecker) =>
            new(
                AccessRepository,
                ReservationRepository,
                ResourceRepository,
                ProfileReader,
                FacilityRepository,
                VenueProfileRepository,
                ContactReader,
                NullLogger<GetGuestReservationViewQueryHandler>.Instance,
                Localizer,
                financeReader: null,
                capabilityResolver: null,
                featureChecker: featureChecker
            );

        public CancelGuestReservationCommandHandler CreateCancelHandler(
            IFeatureChecker? featureChecker
        ) =>
            new(
                AccessRepository,
                ReservationRepository,
                ResourceRepository,
                ProfileReader,
                FacilityRepository,
                VenueProfileRepository,
                Substitute.For<IBookingHoldRepository>(),
                Substitute.For<IBookingStatusHistoryRepository>(),
                Substitute.For<ICapacityLedgerEntryRepository>(),
                Substitute.For<IResourceCapacityBucketRepository>(),
                Substitute.For<IBookingIdempotencyRecordRepository>(),
                Substitute.For<IQuotaCounterService>(),
                Substitute.For<IVenueUnitOfWork>(),
                NullLogger<CancelGuestReservationCommandHandler>.Instance,
                Localizer,
                featureChecker
            );
    }
}

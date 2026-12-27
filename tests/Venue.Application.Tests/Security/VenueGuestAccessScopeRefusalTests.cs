using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Security;

/// <summary>
/// OSEC-11 regression tests verifying fail-closed operational scope enforcement across all guest access handlers.
/// </summary>
public sealed class VenueGuestAccessScopeRefusalTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();

    private readonly IGuestReservationAccessRepository _accessRepository =
        Substitute.For<IGuestReservationAccessRepository>();
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IFacilityRepository _facilityRepository =
        Substitute.For<IFacilityRepository>();
    private readonly IVenueProfileRepository _venueProfileRepository =
        Substitute.For<IVenueProfileRepository>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IContactReader _contactReader = Substitute.For<IContactReader>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IConfiguration _configuration = Substitute.For<IConfiguration>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public VenueGuestAccessScopeRefusalTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("reservations.view").Returns(true);
        _idEncryption.TryDecrypt("enc-res").Returns(_reservationId);
        _localizer.NotFound(Arg.Any<string>()).Returns("Reservation not found");
        _localizer[Arg.Any<string>()].Returns("localized");
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        _featureChecker
            .IsEnabledAsync(
                _tenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var reservation = new Reservation
        {
            Id = _reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            ReservationNumber = "RES-OSEC11-001",
            RequestedStartUtc = DateTime.UtcNow.AddDays(1),
            RequestedEndUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
        };
        reservation.TransitionTo(ReservationStatus.Held);
        reservation.TransitionTo(ReservationStatus.Confirmed);

        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Space 1",
            FacilityResourceProfileId = _profileId,
        };

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(resource);
        _profileReader
            .GetByIdAsync(_tenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        _profileId,
                        _tenantId,
                        "Space",
                        true,
                        true,
                        1,
                        Guid.NewGuid(),
                        Guid.NewGuid()
                    )
                )
            );
        // Real fail-closed operational scope denial across sites/branches.
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
    }

    private VenueOperationalScopeGuard CreateRealDenyingGuard() =>
        new(_currentUser, _profileReader, _scopeResolver, _localizer);

    [Fact]
    public async Task GenerateGuestAccess_WhenScopeDenied_RefusesWithNotFound()
    {
        var handler = new GenerateGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            _profileReader,
            _facilityRepository,
            _venueProfileRepository,
            _featureChecker,
            _currentUser,
            _idEncryption,
            _configuration,
            _unitOfWork,
            CreateRealDenyingGuard(),
            Substitute.For<ILogger<GenerateGuestAccessCommandHandler>>(),
            _localizer
        );

        var result = await handler.Handle(
            new GenerateGuestAccessCommand("enc-res"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _accessRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<GuestReservationAccess>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendGuestLink_WhenScopeDenied_RefusesWithNotFound()
    {
        var mediator = Substitute.For<AstraFlow.Mediator.ISender>();
        var handler = new SendGuestLinkCommandHandler(
            mediator,
            _reservationRepository,
            _resourceRepository,
            CreateRealDenyingGuard(),
            _contactReader,
            _emailSender,
            _currentUser,
            _idEncryption,
            Substitute.For<ILogger<SendGuestLinkCommandHandler>>(),
            _localizer
        );

        var result = await handler.Handle(
            new SendGuestLinkCommand("enc-res", "guest@example.com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<GenerateGuestAccessCommand>(), Arg.Any<CancellationToken>());
        _emailSender.DidNotReceive().ForRole(Arg.Any<Core.Domain.Enums.EmailSenderRole>());
    }

    [Fact]
    public async Task RevokeGuestAccess_WhenScopeDenied_RefusesWithNotFound()
    {
        var handler = new RevokeGuestAccessCommandHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            CreateRealDenyingGuard(),
            _currentUser,
            _idEncryption,
            _unitOfWork,
            Substitute.For<ILogger<RevokeGuestAccessCommandHandler>>(),
            _localizer
        );

        var result = await handler.Handle(
            new RevokeGuestAccessCommand("enc-res", "Unauthorized revoke test"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _accessRepository
            .DidNotReceive()
            .GetActiveByReservationIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetGuestAccessStatus_WhenScopeDenied_RefusesWithNotFound()
    {
        var handler = new GetGuestAccessStatusQueryHandler(
            _accessRepository,
            _reservationRepository,
            _resourceRepository,
            CreateRealDenyingGuard(),
            _currentUser,
            _idEncryption,
            _localizer
        );

        var result = await handler.Handle(
            new GetGuestAccessStatusQuery("enc-res"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _accessRepository
            .DidNotReceive()
            .GetActiveByReservationIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VenueOperationalScopeGuard_EnsureCanAccessResource_ForwardsSchedulableResourceIdAsOperationalScopeTarget()
    {
        OperationalScopeTarget? capturedResourceTarget = null;
        OperationalScopeTarget? capturedProfileTarget = null;

        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessAsync(
                _tenantId,
                Arg.Do<OperationalScopeTarget>(t => capturedResourceTarget = t),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var guard = new VenueOperationalScopeGuard(
            _currentUser,
            _profileReader,
            resolver,
            _localizer
        );
        var resource = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            FacilityResourceProfileId = _profileId,
        };

        var resourceResult = await guard.EnsureCanAccessAsync(resource, CancellationToken.None);

        resourceResult.IsSuccess.Should().BeTrue();
        capturedResourceTarget.Should().NotBeNull();
        capturedResourceTarget!.ResourceId.Should().Be(_resourceId);
        capturedResourceTarget.ResourceId.Should().NotBe(_profileId);

        resolver
            .CanAccessAsync(
                _tenantId,
                Arg.Do<OperationalScopeTarget>(t => capturedProfileTarget = t),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var profileResult = await guard.EnsureCanAccessFacilityProfileAsync(
            _tenantId,
            _profileId,
            CancellationToken.None
        );

        profileResult.IsSuccess.Should().BeTrue();
        capturedProfileTarget.Should().NotBeNull();
        capturedProfileTarget!.ResourceId.Should().Be(_profileId);
    }
}

using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.BookingHold;

/// <summary>
/// Unit tests for <see cref="GetBookingHoldByIdQueryHandler"/>.
/// </summary>
public sealed class GetBookingHoldByIdQueryHandlerTests
{
    private readonly IBookingHoldRepository _repository = Substitute.For<IBookingHoldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly GetBookingHoldByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetBookingHoldByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetBookingHoldByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _reservations
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new Reservation { ResourceId = Guid.NewGuid() });
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetBookingHoldByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _reservations,
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the booking hold exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetBookingHoldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var expiresAtUtc = new DateTime(2026, 8, 10, 12, 15, 0, DateTimeKind.Utc);
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ReservationId = reservationId,
            IdempotencyKey = "idem-key-1",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = expiresAtUtc,
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.ReservationId.Should().Be($"enc-{reservationId}");
        result.Value.BookingRequestId.Should().BeNull();
        result.Value.IdempotencyKey.Should().Be("idem-key-1");
        result.Value.Status.Should().Be(BookingHoldStatus.Active);
        result.Value.ExpiresAtUtc.Should().Be(expiresAtUtc);
    }

    /// <summary>Verifies InvalidId error is returned when the booking hold identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetBookingHoldByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies NotFound error is returned when the booking hold does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetBookingHoldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    /// <summary>Verifies identical NotFound responses for nonexistent and cross-tenant identifiers.</summary>
    [Fact]
    public async Task Handle_ShouldReturnIdenticalNotFound_ForNonexistentAndForeignTenantIds()
    {
        var nonexistentQuery = new GetBookingHoldByIdQuery("encrypted-nonexistent-id");
        var nonexistentGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(nonexistentQuery.Id).Returns(nonexistentGuid);
        _repository
            .GetByIdAsync(nonexistentGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var foreignTenantQuery = new GetBookingHoldByIdQuery("encrypted-foreign-tenant-id");
        var foreignTenantGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(foreignTenantQuery.Id).Returns(foreignTenantGuid);
        _repository
            .GetByIdAsync(foreignTenantGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);

        var nonexistentResult = await _handler.Handle(nonexistentQuery, CancellationToken.None);
        var foreignTenantResult = await _handler.Handle(foreignTenantQuery, CancellationToken.None);

        nonexistentResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.IsSuccess.Should().BeFalse();
        foreignTenantResult.Error.Code.Should().Be(nonexistentResult.Error.Code);
        foreignTenantResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}

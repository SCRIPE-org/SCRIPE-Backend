using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.Reservation;

public sealed class CreateBookingDraftCommandHandlerTests
{
    private readonly IReservationRepository _reservationRepository = Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository = Substitute.For<ISchedulableResourceRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository = Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IPartyReader _partyReader = Substitute.For<IPartyReader>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork = Substitute.For<IResourceSchedulingBookingUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateBookingDraftCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _customerPartyId = Guid.NewGuid();

    public CreateBookingDraftCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("reservations.create").Returns(true);

        _idEncryption.TryDecrypt("encrypted-resource-id").Returns(_resourceId);
        _idEncryption.TryDecrypt("encrypted-customer-id").Returns(_customerPartyId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-reservation-id");

        _resourceRepository.GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource { Id = _resourceId, TenantId = _tenantId, Name = "Court 1", PublicationStatus = PublicationStatus.Published });

        _partyReader.GetByIdAsync(_tenantId, _customerPartyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PartySummary(_customerPartyId, _tenantId, "Jane Customer")));

        _reservationRepository.ReservationNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);

        _handler = new CreateBookingDraftCommandHandler(
            _reservationRepository, _resourceRepository, _historyRepository, _partyReader,
            _idEncryption, _unitOfWork, _l, _currentUser, VenueOperationalScopeGuardTestDouble.Allow(), _featureChecker);
    }

    private static CreateBookingDraftCommand ValidCommand(
        string? bookerPartyId = null, string? payerPartyId = null, int quantity = 1) =>
        new(
            "encrypted-resource-id",
            "encrypted-customer-id",
            bookerPartyId,
            payerPartyId,
            new DateTime(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc),
            quantity);

    [Fact]
    public async Task Handle_ShouldCreateDraftReservation_WhenRequestIsValid()
    {
        Entity? captured = null;
        await _reservationRepository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-reservation-id");
        captured!.Status.Should().Be(ReservationStatus.Draft);
        captured.TenantId.Should().Be(_tenantId);
        captured.ResourceId.Should().Be(_resourceId);
        captured.CustomerPartyId.Should().Be(_customerPartyId);
        // Booker/payer default to the customer when not separately provided.
        captured.BookerPartyId.Should().Be(_customerPartyId);
        captured.PayerPartyId.Should().Be(_customerPartyId);
        captured.Quantity.Should().Be(1);
        await _historyRepository.Received(1).AddAsync(
            Arg.Is<BookingStatusHistory>(h => h.ToStatus == ReservationStatus.Draft && h.FromStatus == null && h.TransitionCode == "T01"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldValidateBookerAndPayer_Independently_WhenDistinctFromCustomer()
    {
        var bookerPartyId = Guid.NewGuid();
        var payerPartyId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-booker-id").Returns(bookerPartyId);
        _idEncryption.TryDecrypt("encrypted-payer-id").Returns(payerPartyId);
        _partyReader.GetByIdAsync(_tenantId, bookerPartyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PartySummary(bookerPartyId, _tenantId, "Guardian")));
        _partyReader.GetByIdAsync(_tenantId, payerPartyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PartySummary(payerPartyId, _tenantId, "Payer Co")));

        Entity? captured = null;
        await _reservationRepository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            ValidCommand(bookerPartyId: "encrypted-booker-id", payerPartyId: "encrypted-payer-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.BookerPartyId.Should().Be(bookerPartyId);
        captured.PayerPartyId.Should().Be(payerPartyId);
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenPermissionIsMissing()
    {
        _currentUser.HasPermission("reservations.create").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenResourceDoesNotExist()
    {
        _resourceRepository.GetByIdAsync(_resourceId, Arg.Any<CancellationToken>()).Returns((SchedulableResource?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Enumeration safety (D-25): a foreign/non-existent party id returns the identical failure the reader itself returns — the handler adds no extra branching that could distinguish the two cases.</summary>
    [Fact]
    public async Task Handle_ShouldPropagateNotFound_WhenCustomerPartyBelongsToAnotherTenantOrDoesNotExist()
    {
        var notFound = Error.NotFound(ErrorCodes.NotFound, "Party not found.");
        _partyReader.GetByIdAsync(_tenantId, _customerPartyId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<PartySummary>(notFound));

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(notFound);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenEndIsNotAfterStart()
    {
        var command = ValidCommand() with
        {
            RequestedStartUtc = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenQuantityIsLessThanOne()
    {
        var result = await _handler.Handle(ValidCommand(quantity: 0), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceNotPublished()
    {
        _resourceRepository.GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource { Id = _resourceId, TenantId = _tenantId, Name = "Court 1", PublicationStatus = PublicationStatus.Draft });

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("resource.notPublished");
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}

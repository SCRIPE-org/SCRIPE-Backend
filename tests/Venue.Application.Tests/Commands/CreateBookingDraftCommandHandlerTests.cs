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
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IContactReader _contactReader = Substitute.For<IContactReader>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository =
        Substitute.For<IBookingIdempotencyRecordRepository>();
    private readonly CreateBookingDraftCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _customerContactId = Guid.NewGuid();

    public CreateBookingDraftCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("reservations.create").Returns(true);

        _idEncryption.TryDecrypt("encrypted-resource-id").Returns(_resourceId);
        _idEncryption.TryDecrypt("encrypted-customer-id").Returns(_customerContactId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-reservation-id");

        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court 1",
                    PublicationStatus = PublicationStatus.Published,
                }
            );

        _contactReader
            .GetByIdAsync(_tenantId, _customerContactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new ContactSummary(_customerContactId, _tenantId, "Jane Customer"))
            );

        _reservationRepository
            .ReservationNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _idempotencyRepository
            .GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null);

        _handler = new CreateBookingDraftCommandHandler(
            _reservationRepository,
            _resourceRepository,
            _historyRepository,
            _contactReader,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            VenueOperationalScopeGuardTestDouble.Allow(),
            _featureChecker,
            _idempotencyRepository
        );
    }

    private static CreateBookingDraftCommand ValidCommand(
        string? bookerContactId = null,
        string? payerContactId = null,
        int quantity = 1,
        string? idempotencyKey = null
    ) =>
        new(
            "encrypted-resource-id",
            "encrypted-customer-id",
            bookerContactId,
            payerContactId,
            new DateTime(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc),
            quantity,
            idempotencyKey
        );

    [Fact]
    public async Task Handle_ShouldCreateDraftReservation_WhenRequestIsValid()
    {
        Entity? captured = null;
        await _reservationRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-reservation-id");
        captured!.Status.Should().Be(ReservationStatus.Draft);
        captured.TenantId.Should().Be(_tenantId);
        captured.ResourceId.Should().Be(_resourceId);
        captured.CustomerContactId.Should().Be(_customerContactId);
        // Booker/payer default to the customer when not separately provided.
        captured.BookerContactId.Should().Be(_customerContactId);
        captured.PayerContactId.Should().Be(_customerContactId);
        captured.Quantity.Should().Be(1);
        await _historyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(h =>
                    h.ToStatus == ReservationStatus.Draft
                    && h.FromStatus == null
                    && h.TransitionCode == "T01"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReplaysDraftReceipt_ForSameKeyAndPayload()
    {
        BookingIdempotencyRecord? receipt = null;
        await _idempotencyRepository.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => receipt = record),
            Arg.Any<CancellationToken>()
        );
        _idempotencyRepository
            .GetAsync(
                "ResourceSchedulingBooking.CreateBookingDraft",
                "draft-intent",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(receipt));
        var command = ValidCommand(idempotencyKey: "draft-intent");

        var first = await _handler.Handle(command, CancellationToken.None);
        var replay = await _handler.Handle(command, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        replay.IsSuccess.Should().BeTrue();
        replay.Value.Should().Be(first.Value);
        await _reservationRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .Received(1)
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsDifferentPayloadForPreviouslyUsedKey()
    {
        BookingIdempotencyRecord? receipt = null;
        await _idempotencyRepository.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => receipt = record),
            Arg.Any<CancellationToken>()
        );
        _idempotencyRepository
            .GetAsync(
                "ResourceSchedulingBooking.CreateBookingDraft",
                "draft-intent",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(receipt));
        var command = ValidCommand(idempotencyKey: "draft-intent");
        (await _handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();

        var replay = await _handler.Handle(command with { Quantity = 2 }, CancellationToken.None);

        replay.IsSuccess.Should().BeFalse();
        replay.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _reservationRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RecoversFromConcurrentReceiptWinner_OnlyWhenCommittedMatchingReceiptExists()
    {
        BookingIdempotencyRecord? receipt = null;
        var lookupCount = 0;
        await _idempotencyRepository.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => receipt = record),
            Arg.Any<CancellationToken>()
        );
        _idempotencyRepository
            .GetAsync(
                "ResourceSchedulingBooking.CreateBookingDraft",
                "draft-intent",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(++lookupCount == 1 ? null : receipt));
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromException<int>(
                    new InvalidOperationException("simulated receipt uniqueness race")
                )
            );

        var result = await _handler.Handle(
            ValidCommand(idempotencyKey: "draft-intent"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-reservation-id");
        _unitOfWork.Received(1).ClearTrackingAfterFailedSave();
        await _reservationRepository
            .Received(1)
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RethrowsSaveFailure_WhenNoCommittedReceiptCanBeReplayed()
    {
        var saveFailure = new InvalidOperationException("unrelated persistence failure");
        _idempotencyRepository
            .GetAsync(
                "ResourceSchedulingBooking.CreateBookingDraft",
                "draft-intent",
                Arg.Any<CancellationToken>()
            )
            .Returns((BookingIdempotencyRecord?)null);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(saveFailure));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(ValidCommand(idempotencyKey: "draft-intent"), CancellationToken.None)
        );

        exception.Should().BeSameAs(saveFailure);
        _unitOfWork.Received(1).ClearTrackingAfterFailedSave();
    }

    [Fact]
    public async Task Handle_ShouldValidateBookerAndPayer_Independently_WhenDistinctFromCustomer()
    {
        var bookerContactId = Guid.NewGuid();
        var payerContactId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-booker-id").Returns(bookerContactId);
        _idEncryption.TryDecrypt("encrypted-payer-id").Returns(payerContactId);
        _contactReader
            .GetByIdAsync(_tenantId, bookerContactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(bookerContactId, _tenantId, "Guardian")));
        _contactReader
            .GetByIdAsync(_tenantId, payerContactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(payerContactId, _tenantId, "Payer Co")));

        Entity? captured = null;
        await _reservationRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            ValidCommand(bookerContactId: "encrypted-booker-id", payerContactId: "encrypted-payer-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured!.BookerContactId.Should().Be(bookerContactId);
        captured.PayerContactId.Should().Be(payerContactId);
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenPermissionIsMissing()
    {
        _currentUser.HasPermission("reservations.create").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenResourceDoesNotExist()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns((SchedulableResource?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Enumeration safety (D-25): a foreign/non-existent contact id returns the identical failure the reader itself returns — the handler adds no extra branching that could distinguish the two cases.</summary>
    [Fact]
    public async Task Handle_ShouldPropagateNotFound_WhenCustomerContactBelongsToAnotherTenantOrDoesNotExist()
    {
        var notFound = Error.NotFound(ErrorCodes.NotFound, "Contact not found.");
        _contactReader
            .GetByIdAsync(_tenantId, _customerContactId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ContactSummary>(notFound));

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(notFound);
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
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
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenQuantityIsLessThanOne()
    {
        var result = await _handler.Handle(ValidCommand(quantity: 0), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceNotPublished()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court 1",
                    PublicationStatus = PublicationStatus.Draft,
                }
            );

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("resource.notPublished");
        await _reservationRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateDraftReservation_WhenBookingEndsAtMidnightBoundary()
    {
        Entity? captured = null;
        await _reservationRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var command = ValidCommand() with
        {
            RequestedStartUtc = new DateTime(2026, 3, 1, 23, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!
            .RequestedStartUtc.Should()
            .Be(new DateTime(2026, 3, 1, 23, 0, 0, DateTimeKind.Utc));
        captured.RequestedEndUtc.Should().Be(new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc));
        captured.Status.Should().Be(ReservationStatus.Draft);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateDraftReservation_WhenBookingIsHalfHourEndingAtMidnight()
    {
        Entity? captured = null;
        await _reservationRepository.AddAsync(
            Arg.Do<Entity>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var command = ValidCommand() with
        {
            RequestedStartUtc = new DateTime(2026, 3, 1, 23, 30, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc),
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!
            .RequestedStartUtc.Should()
            .Be(new DateTime(2026, 3, 1, 23, 30, 0, DateTimeKind.Utc));
        captured.RequestedEndUtc.Should().Be(new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc));
        captured.Status.Should().Be(ReservationStatus.Draft);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

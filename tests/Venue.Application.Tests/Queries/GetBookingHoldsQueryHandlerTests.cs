using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.BookingHold;

public sealed class GetBookingHoldsQueryHandlerTests
{
    private readonly IBookingHoldRepository _repository = Substitute.For<IBookingHoldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetBookingHoldsQueryHandler _handler;

    public GetBookingHoldsQueryHandlerTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _reservations
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new Reservation { ResourceId = Guid.NewGuid() });
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetBookingHoldsQueryHandler(
            _repository,
            _idEncryption,
            _mapper,
            _l,
            _reservations,
            _resources,
            _scope,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        var query = new GetBookingHoldsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ReservationId = Guid.NewGuid(),
                IdempotencyKey = "k1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                ReservationId = Guid.NewGuid(),
                IdempotencyKey = "k2",
            },
        };
        var dtos = new List<BookingHoldListResponse>
        {
            new(
                "enc-1",
                "enc-reservation-1",
                BookingHoldStatus.Active,
                DateTime.UtcNow.AddMinutes(15),
                DateTime.UtcNow
            ),
            new(
                "enc-2",
                "enc-reservation-2",
                BookingHoldStatus.Converted,
                DateTime.UtcNow.AddMinutes(15),
                DateTime.UtcNow
            ),
        };

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, items.Count));
        _mapper.Map<List<BookingHoldListResponse>>(items).Returns(dtos);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEquivalentTo(dtos, options => options.WithStrictOrdering());
        result.Value.TotalCount.Should().Be(2);
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyPagedResult_WhenNoItemsExist()
    {
        var query = new GetBookingHoldsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<BookingHoldListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.PageNumber.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldDecryptAndForwardReservationIdFilter_ToRepository()
    {
        var reservationGuid = Guid.NewGuid();
        var query = new GetBookingHoldsQuery(
            Page: 2,
            PageSize: 10,
            ReservationId: "encrypted-reservation-id"
        );
        var items = new List<Entity>();

        _idEncryption.TryDecrypt("encrypted-reservation-id").Returns(reservationGuid);
        _repository
            .GetPagedAsync(
                2,
                10,
                reservationGuid,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<BookingHoldListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                2,
                10,
                reservationGuid,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenReservationIdFilterIsMalformed()
    {
        var query = new GetBookingHoldsQuery(ReservationId: "not-a-real-id");
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldUseDefaultPageAndPageSize_WhenNotSpecified()
    {
        var query = new GetBookingHoldsQuery();
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<BookingHoldListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

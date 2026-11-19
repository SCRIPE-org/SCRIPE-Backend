using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.BookingRequest;

/// <summary>
/// Unit tests for <see cref="GetBookingRequestsQueryHandler"/>.
/// </summary>
public sealed class GetBookingRequestsQueryHandlerTests
{
    private readonly IBookingRequestRepository _repository =
        Substitute.For<IBookingRequestRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetBookingRequestsQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetBookingRequestsQueryHandlerTests"/> class.
    /// </summary>
    public GetBookingRequestsQueryHandlerTests()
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
        _handler = new GetBookingRequestsQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _reservations,
            _resources,
            _scope,
            _currentUser
        );
    }

    /// <summary>Verifies mapped list items and pagination metadata when booking requests exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        var query = new GetBookingRequestsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>
        {
            new() { Id = Guid.NewGuid(), ReservationId = Guid.NewGuid() },
            new() { Id = Guid.NewGuid(), ReservationId = Guid.NewGuid() },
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

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Count.Should().Be(2);
        result.Value.Items[0].Id.Should().Be($"enc-{items[0].Id}");
        result.Value.Items[0].ReservationId.Should().Be($"enc-{items[0].ReservationId}");
        result.Value.Items[1].Id.Should().Be($"enc-{items[1].Id}");
        result.Value.Items[1].ReservationId.Should().Be($"enc-{items[1].ReservationId}");
        result.Value.TotalCount.Should().Be(2);
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    /// <summary>Verifies an empty paged result is returned when no booking requests exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnEmptyPagedResult_WhenNoItemsExist()
    {
        var query = new GetBookingRequestsQuery(Page: 1, PageSize: 20);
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

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.PageNumber.Should().Be(1);
    }

    /// <summary>Verifies an encrypted reservation filter is decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ShouldDecryptAndForwardReservationIdFilter_ToRepository()
    {
        var reservationGuid = Guid.NewGuid();
        var query = new GetBookingRequestsQuery(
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

    /// <summary>Verifies malformed reservation filter identifiers fail with InvalidFormat.</summary>
    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenReservationIdFilterIsMalformed()
    {
        var query = new GetBookingRequestsQuery(ReservationId: "not-a-real-id");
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

    /// <summary>Verifies default page number and page size are applied when omitted.</summary>
    [Fact]
    public async Task Handle_ShouldUseDefaultPageAndPageSize_WhenNotSpecified()
    {
        var query = new GetBookingRequestsQuery();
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

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

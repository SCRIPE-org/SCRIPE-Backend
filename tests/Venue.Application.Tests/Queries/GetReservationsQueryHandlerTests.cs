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

using Entity = Venue.Domain.Entities.Reservation;

public sealed class GetReservationsQueryHandlerTests
{
    private readonly IReservationRepository _repository = Substitute.For<IReservationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetReservationsQueryHandler _handler;

    public GetReservationsQueryHandlerTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetReservationsQueryHandler(
            _repository,
            _idEncryption,
            _mapper,
            _l,
            _resources,
            _scope,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        var query = new GetReservationsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ReservationNumber = "RES-1",
                ResourceId = Guid.NewGuid(),
            },
            new()
            {
                Id = Guid.NewGuid(),
                ReservationNumber = "RES-2",
                ResourceId = Guid.NewGuid(),
            },
        };
        var dtos = new List<ReservationListResponse>
        {
            new(
                "enc-1",
                "RES-1",
                ReservationStatus.Draft,
                "enc-resource-1",
                DateTime.UtcNow,
                DateTime.UtcNow.AddHours(1),
                1,
                DateTime.UtcNow
            ),
            new(
                "enc-2",
                "RES-2",
                ReservationStatus.Held,
                "enc-resource-2",
                DateTime.UtcNow,
                DateTime.UtcNow.AddHours(1),
                2,
                DateTime.UtcNow
            ),
        };

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, items.Count));
        _mapper.Map<List<ReservationListResponse>>(items).Returns(dtos);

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
        var query = new GetReservationsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<ReservationListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.PageNumber.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldDecryptAndForwardResourceIdFilter_ToRepository()
    {
        var resourceGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 2,
            PageSize: 10,
            ResourceId: "encrypted-resource-id"
        );
        var items = new List<Entity>();

        _idEncryption.TryDecrypt("encrypted-resource-id").Returns(resourceGuid);
        _repository
            .GetPagedAsync(
                2,
                10,
                resourceGuid,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<ReservationListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                2,
                10,
                resourceGuid,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceIdFilterIsMalformed()
    {
        var query = new GetReservationsQuery(ResourceId: "not-a-real-id");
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
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldDecryptAndForwardCustomerPartyIdFilter_ToRepository()
    {
        var customerGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 1,
            PageSize: 20,
            CustomerPartyId: "enc-customer-party-id"
        );
        var items = new List<Entity>();

        _idEncryption.TryDecrypt("enc-customer-party-id").Returns(customerGuid);
        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                customerGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<ReservationListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                customerGuid,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldAcceptRawGuidCustomerPartyId_WhenEncryptionFails()
    {
        var rawGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 1,
            PageSize: 20,
            CustomerPartyId: rawGuid.ToString()
        );
        var items = new List<Entity>();

        _idEncryption.TryDecrypt(rawGuid.ToString()).Returns((Guid?)null);
        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                rawGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<ReservationListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                rawGuid,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenCustomerPartyIdFilterIsMalformed()
    {
        var query = new GetReservationsQuery(CustomerPartyId: "invalid-party-uuid");
        _idEncryption.TryDecrypt("invalid-party-uuid").Returns((Guid?)null);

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
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldUseDefaultPageAndPageSize_WhenNotSpecified()
    {
        var query = new GetReservationsQuery();
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)items, 0));
        _mapper.Map<List<ReservationListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

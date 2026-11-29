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

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>
/// Unit tests for <see cref="GetReservationsQueryHandler"/>.
/// </summary>
public sealed class GetReservationsQueryHandlerTests
{
    private readonly IReservationRepository _repository = Substitute.For<IReservationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetReservationsQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetReservationsQueryHandlerTests"/> class.
    /// </summary>
    public GetReservationsQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetReservationsQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _resources,
            _scope,
            _currentUser
        );
    }

    /// <summary>Verifies mapped list items and pagination metadata when reservations exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        var query = new GetReservationsQuery(Page: 1, PageSize: 20);
        var startUtc = new DateTime(2026, 8, 10, 10, 0, 0, DateTimeKind.Utc);
        var held = new Entity
        {
            Id = Guid.NewGuid(),
            ReservationNumber = "RES-2",
            ResourceId = Guid.NewGuid(),
            RequestedStartUtc = startUtc.AddHours(2),
            RequestedEndUtc = startUtc.AddHours(3),
            Quantity = 2,
        };
        held.TransitionTo(ReservationStatus.Held);

        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ReservationNumber = "RES-1",
                ResourceId = Guid.NewGuid(),
                RequestedStartUtc = startUtc,
                RequestedEndUtc = startUtc.AddHours(1),
                Quantity = 1,
            },
            held,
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

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Count.Should().Be(2);
        result.Value.Items[0].Id.Should().Be($"enc-{items[0].Id}");
        result.Value.Items[0].ReservationNumber.Should().Be("RES-1");
        result.Value.Items[0].Status.Should().Be(ReservationStatus.Draft);
        result.Value.Items[0].ResourceId.Should().Be($"enc-{items[0].ResourceId}");
        result.Value.Items[0].Quantity.Should().Be(1);
        result.Value.Items[1].Id.Should().Be($"enc-{items[1].Id}");
        result.Value.Items[1].ReservationNumber.Should().Be("RES-2");
        result.Value.Items[1].Status.Should().Be(ReservationStatus.Held);
        result.Value.Items[1].ResourceId.Should().Be($"enc-{items[1].ResourceId}");
        result.Value.Items[1].Quantity.Should().Be(2);
        result.Value.TotalCount.Should().Be(2);
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    /// <summary>Verifies an empty paged result is returned when no reservations exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnEmptyPagedResult_WhenNoItemsExist()
    {
        var query = new GetReservationsQuery(Page: 1, PageSize: 20);
        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)new List<Entity>(), 0));

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.PageNumber.Should().Be(1);
    }

    /// <summary>Verifies an encrypted resource filter is decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ShouldDecryptAndForwardResourceIdFilter_ToRepository()
    {
        var resourceGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 2,
            PageSize: 10,
            ResourceId: "encrypted-resource-id"
        );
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
            .Returns(((IReadOnlyList<Entity>)new List<Entity>(), 0));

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

    /// <summary>Verifies malformed resource filter identifiers fail with InvalidFormat.</summary>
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

    /// <summary>Verifies an encrypted customer party filter is decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ShouldDecryptAndForwardCustomerPartyIdFilter_ToRepository()
    {
        var customerGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 1,
            PageSize: 20,
            CustomerPartyId: "enc-customer-party-id"
        );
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
            .Returns(((IReadOnlyList<Entity>)new List<Entity>(), 0));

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

    /// <summary>Verifies a raw GUID customer party filter is accepted when decryption returns null.</summary>
    [Fact]
    public async Task Handle_ShouldAcceptRawGuidCustomerPartyId_WhenEncryptionFails()
    {
        var rawGuid = Guid.NewGuid();
        var query = new GetReservationsQuery(
            Page: 1,
            PageSize: 20,
            CustomerPartyId: rawGuid.ToString()
        );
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
            .Returns(((IReadOnlyList<Entity>)new List<Entity>(), 0));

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

    /// <summary>Verifies malformed customer party filter identifiers fail with InvalidFormat.</summary>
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

    /// <summary>Verifies default page number and page size are applied when omitted.</summary>
    [Fact]
    public async Task Handle_ShouldUseDefaultPageAndPageSize_WhenNotSpecified()
    {
        var query = new GetReservationsQuery();
        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Entity>)new List<Entity>(), 0));

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

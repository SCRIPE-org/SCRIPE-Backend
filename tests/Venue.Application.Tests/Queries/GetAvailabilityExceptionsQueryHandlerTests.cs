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

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>
/// Unit tests for <see cref="GetAvailabilityExceptionsQueryHandler"/>.
/// </summary>
public sealed class GetAvailabilityExceptionsQueryHandlerTests
{
    private readonly IAvailabilityExceptionRepository _repository =
        Substitute.For<IAvailabilityExceptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetAvailabilityExceptionsQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetAvailabilityExceptionsQueryHandlerTests"/> class.
    /// </summary>
    public GetAvailabilityExceptionsQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetAvailabilityExceptionsQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            _resources,
            _scope,
            _currentUser
        );
    }

    /// <summary>Verifies mapped list items and pagination metadata when exceptions exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        var query = new GetAvailabilityExceptionsQuery(Page: 1, PageSize: 20);
        var startUtc = new DateTime(2026, 8, 10, 8, 0, 0, DateTimeKind.Utc);
        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ResourceId = Guid.NewGuid(),
                StartUtc = startUtc,
                EndUtc = startUtc.AddHours(1),
                Mode = AvailabilityExceptionMode.Closed,
                Priority = 0,
                Reason = "Storm",
                TimeZoneId = "UTC",
            },
            new()
            {
                Id = Guid.NewGuid(),
                ResourceId = Guid.NewGuid(),
                StartUtc = startUtc.AddHours(2),
                EndUtc = startUtc.AddHours(4),
                Mode = AvailabilityExceptionMode.Open,
                Priority = 5,
                Reason = "Private event",
                TimeZoneId = "UTC",
            },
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
        result.Value.Items[0].ResourceId.Should().Be($"enc-{items[0].ResourceId}");
        result.Value.Items[0].Mode.Should().Be(AvailabilityExceptionMode.Closed);
        result.Value.Items[0].Priority.Should().Be(0);
        result.Value.Items[1].Id.Should().Be($"enc-{items[1].Id}");
        result.Value.Items[1].ResourceId.Should().Be($"enc-{items[1].ResourceId}");
        result.Value.Items[1].Mode.Should().Be(AvailabilityExceptionMode.Open);
        result.Value.Items[1].Priority.Should().Be(5);
        result.Value.TotalCount.Should().Be(2);
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    /// <summary>Verifies an empty paged result is returned when no exceptions exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnEmptyPagedResult_WhenNoItemsExist()
    {
        var query = new GetAvailabilityExceptionsQuery(Page: 1, PageSize: 20);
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

    /// <summary>Verifies an encrypted resource filter is decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ShouldDecryptAndForwardResourceIdFilter_ToRepository()
    {
        var resourceGuid = Guid.NewGuid();
        var query = new GetAvailabilityExceptionsQuery(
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
                resourceGuid,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Verifies malformed resource filter identifiers fail with InvalidFormat.</summary>
    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceIdFilterIsMalformed()
    {
        var query = new GetAvailabilityExceptionsQuery(ResourceId: "not-a-real-id");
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
        var query = new GetAvailabilityExceptionsQuery();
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

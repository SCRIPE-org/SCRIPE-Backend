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

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

public sealed class GetAvailabilityCalendarsQueryHandlerTests
{
    private readonly IAvailabilityCalendarRepository _repository =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetAvailabilityCalendarsQueryHandler _handler;

    public GetAvailabilityCalendarsQueryHandlerTests()
    {
        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");
        _resources
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SchedulableResource());
        _handler = new GetAvailabilityCalendarsQueryHandler(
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
        var query = new GetAvailabilityCalendarsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ResourceId = Guid.NewGuid(),
                TimeZoneId = "UTC",
            },
            new()
            {
                Id = Guid.NewGuid(),
                ResourceId = Guid.NewGuid(),
                TimeZoneId = "Africa/Cairo",
            },
        };
        var dtos = new List<AvailabilityCalendarListResponse>
        {
            new(
                "enc-1",
                "enc-resource-1",
                "UTC",
                DateTime.UtcNow,
                null,
                AvailabilityCalendarStatus.Active,
                DateTime.UtcNow
            ),
            new(
                "enc-2",
                "enc-resource-2",
                "Africa/Cairo",
                DateTime.UtcNow,
                null,
                AvailabilityCalendarStatus.Active,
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
        _mapper.Map<List<AvailabilityCalendarListResponse>>(items).Returns(dtos);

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
        var query = new GetAvailabilityCalendarsQuery(Page: 1, PageSize: 20);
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
        _mapper.Map<List<AvailabilityCalendarListResponse>>(items).Returns([]);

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
        var query = new GetAvailabilityCalendarsQuery(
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
        _mapper.Map<List<AvailabilityCalendarListResponse>>(items).Returns([]);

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

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceIdFilterIsMalformed()
    {
        var query = new GetAvailabilityCalendarsQuery(ResourceId: "not-a-real-id");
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
        var query = new GetAvailabilityCalendarsQuery();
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
        _mapper.Map<List<AvailabilityCalendarListResponse>>(items).Returns([]);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

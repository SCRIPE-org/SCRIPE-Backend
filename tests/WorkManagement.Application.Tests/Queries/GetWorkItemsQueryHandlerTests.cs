using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using NSubstitute;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Queries;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class GetWorkItemsQueryHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly GetWorkItemsQueryHandler _handler;

    public GetWorkItemsQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _handler = new GetWorkItemsQueryHandler(_repository, _ids);
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedPagedResult_WhenItemsExist()
    {
        // Arrange
        var query = new GetWorkItemsQuery(Page: 1, PageSize: 20);
        var createdAt = DateTime.UtcNow;
        var secondCreatedAt = createdAt.AddMinutes(1);
        var items = new List<Entity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Title = "Prepare training plan",
                Status = WorkItemStatus.Todo,
                Priority = WorkItemPriority.Normal,
                CreatedAt = createdAt,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Title = "Review U12 roster",
                Status = WorkItemStatus.Done,
                Priority = WorkItemPriority.High,
                CreatedAt = secondCreatedAt,
            },
        };
        var dtos = new List<WorkItemListResponse>
        {
            new(
                _ids.Encrypt(items[0].Id),
                "Prepare training plan",
                WorkItemStatus.Todo,
                WorkItemPriority.Normal,
                null,
                null,
                null,
                true,
                createdAt
            ),
            new(
                _ids.Encrypt(items[1].Id),
                "Review U12 roster",
                WorkItemStatus.Done,
                WorkItemPriority.High,
                null,
                null,
                null,
                true,
                secondCreatedAt
            ),
        };

        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Entity>)items, items.Count));
        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEquivalentTo(dtos, options => options.WithStrictOrdering());
        result.Value.TotalCount.Should().Be(2);
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyPagedResult_WhenNoItemsExist()
    {
        // Arrange
        var query = new GetWorkItemsQuery(Page: 1, PageSize: 20);
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Entity>)items, 0));
        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.PageNumber.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldForwardSearchAndOwnerEntityTypeKeyFilters_ToRepository()
    {
        // This handler has no tenant-scoping logic of its own to unit-test -- tenant
        // isolation for the list is enforced one layer below, by the DbContext's global
        // tenant query filter (WorkManagementDbContext.ApplyTenantFilters), which a
        // mocked IWorkItemRepository cannot exercise. What this handler IS responsible
        // for, and what this test asserts instead, is forwarding every query parameter
        // to the repository unmodified rather than dropping or mutating one.
        var query = new GetWorkItemsQuery(
            Page: 2,
            PageSize: 10,
            Search: "training",
            OwnerEntityTypeKey: "party.person"
        );
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(2, 10, "training", "party.person", Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Entity>)items, 0));
        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(2, 10, "training", "party.person", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUseDefaultPageAndPageSize_WhenNotSpecified()
    {
        var query = new GetWorkItemsQuery();
        var items = new List<Entity>();

        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Entity>)items, 0));
        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }
}

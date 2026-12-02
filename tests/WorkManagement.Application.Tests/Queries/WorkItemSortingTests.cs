using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using NSubstitute;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Queries;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Verifies that <see cref="GetWorkItemsQueryHandler"/> forwards sort parameters to
/// <see cref="IWorkItemRepository"/> cleanly.
/// </summary>
public sealed class WorkItemSortingTests
{
    [Fact]
    public async Task Handle_WhenSortParametersProvided_ForwardsSortByAndDirectionToRepository()
    {
        var repository = Substitute.For<IWorkItemRepository>();
        var ids = new SecureIdMapper(new TestSecureIdCodec());
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );

        repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>(), null, "dueAt", "asc")
            .Returns((Array.Empty<Entity>(), 0));

        var handler = new GetWorkItemsQueryHandler(repository, ids, currentUser);
        var result = await handler.Handle(
            new GetWorkItemsQuery(1, 20, null, null, "dueAt", "asc"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(1)
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>(), null, "dueAt", "asc");
    }
}

using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Commands;
using WorkManagement.Application.Queries;
using WorkManagement.Application.Services;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Security;

/// <summary>
/// ORG-NART-13 regression tests verifying WorkManagement handlers and existence checker
/// enforce fail-closed <see cref="IEntityReadAuthorizer"/> checks on <c>OwnerEntityTypeKey</c> /
/// <c>OwnerEntityId</c> bindings across GetById, paged List (including TotalCount + deduplication),
/// Update, Delete, and Exists/ExistsBatch.
/// </summary>
public sealed class WorkItemOwnerAuthorizationTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly Guid _allowedOwnerId = Guid.NewGuid();
    private readonly Guid _deniedOwnerId = Guid.NewGuid();

    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IWorkManagementUnitOfWork _unitOfWork =
        Substitute.For<IWorkManagementUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEntityReadAuthorizer _authorizer = Substitute.For<IEntityReadAuthorizer>();

    public WorkItemOwnerAuthorizationTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(_actorId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        _authorizer
            .CanReadAsync("crm.deal", _allowedOwnerId, Arg.Any<CancellationToken>())
            .Returns(true);
        _authorizer
            .CanReadAsync("crm.deal", _deniedOwnerId, Arg.Any<CancellationToken>())
            .Returns(false);
    }

    private WorkItem MakeOwnedItem(Guid? ownerId, string title) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = title,
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
            OwnerEntityTypeKey = ownerId.HasValue ? "crm.deal" : null,
            OwnerEntityId = ownerId,
            CreatedAt = DateTime.UtcNow,
        };

    [Fact]
    public async Task GetWorkItemById_WhenOwnerAuthorizerDeniesOrMissing_ShouldReturnNotFound()
    {
        var deniedItem = MakeOwnedItem(_deniedOwnerId, "Confidential Deal Task");
        _idEncryption.TryDecrypt("enc-denied").Returns(deniedItem.Id);
        _repository.GetByIdAsync(deniedItem.Id, Arg.Any<CancellationToken>()).Returns(deniedItem);

        var handlerWithAuth = new GetWorkItemByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _currentUser,
            _authorizer
        );
        var deniedResult = await handlerWithAuth.Handle(
            new GetWorkItemByIdQuery("enc-denied"),
            CancellationToken.None
        );
        deniedResult.IsSuccess.Should().BeFalse();
        deniedResult.Error.Code.Should().Be(ErrorCodes.NotFound);

        var handlerWithoutAuth = new GetWorkItemByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _currentUser
        );
        var failClosedResult = await handlerWithoutAuth.Handle(
            new GetWorkItemByIdQuery("enc-denied"),
            CancellationToken.None
        );
        failClosedResult.IsSuccess.Should().BeFalse();
        failClosedResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetWorkItems_ShouldFilterUnauthorizedOwnedItems_AdjustTotalCount_AndDeduplicateOwnerChecks()
    {
        var allowed1 = MakeOwnedItem(_allowedOwnerId, "Allowed 1");
        var allowed2 = MakeOwnedItem(_allowedOwnerId, "Allowed 2");
        var denied = MakeOwnedItem(_deniedOwnerId, "Denied");
        var ownerless = MakeOwnedItem(null, "Team Hygiene");

        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<WorkItem>)[allowed1, allowed2, denied, ownerless], 4));

        var handler = new GetWorkItemsQueryHandler(_repository, _ids, _currentUser, _authorizer);
        var result = await handler.Handle(new GetWorkItemsQuery(1, 20), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Items.Select(i => i.Title)
            .Should()
            .BeEquivalentTo(["Allowed 1", "Allowed 2", "Team Hygiene"]);
        result.Value.TotalCount.Should().Be(3);
        await _authorizer
            .Received(1)
            .CanReadAsync("crm.deal", _allowedOwnerId, Arg.Any<CancellationToken>());
        await _authorizer
            .Received(1)
            .CanReadAsync("crm.deal", _deniedOwnerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAndDeleteAndExistenceChecker_WhenOwnerUnauthorized_ShouldFailClosed()
    {
        var deniedItem = MakeOwnedItem(_deniedOwnerId, "Denied Task");
        var allowedItem = MakeOwnedItem(_allowedOwnerId, "Allowed Task");
        _idEncryption.TryDecrypt("enc-denied").Returns(deniedItem.Id);
        _repository.GetByIdAsync(deniedItem.Id, Arg.Any<CancellationToken>()).Returns(deniedItem);
        _repository.GetByIdAsync(allowedItem.Id, Arg.Any<CancellationToken>()).Returns(allowedItem);
        _repository
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<WorkItem, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([deniedItem, allowedItem]);

        var updateHandler = new UpdateWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            _currentUser,
            _l,
            _authorizer
        );
        var updateResult = await updateHandler.Handle(
            new UpdateWorkItemCommand(
                "enc-denied",
                "Hacked",
                null,
                WorkItemStatus.InProgress,
                WorkItemPriority.High,
                DueAt: null,
                AssignedToId: null,
                IsActive: true
            ),
            CancellationToken.None
        );
        updateResult.IsSuccess.Should().BeFalse();
        updateResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var deleteHandler = new DeleteWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l,
            _authorizer
        );
        var deleteResult = await deleteHandler.Handle(
            new DeleteWorkItemCommand("enc-denied"),
            CancellationToken.None
        );
        deleteResult.IsSuccess.Should().BeFalse();
        deleteResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<WorkItem>());

        var sp = Substitute.For<IServiceProvider>();
        sp.GetService(typeof(IEntityReadAuthorizer)).Returns(_authorizer);
        var checker = new WorkManagementEntityExistenceChecker(_repository, _currentUser, sp);

        (
            await checker.ExistsAsync(
                "workmanagement.work-item",
                deniedItem.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "workmanagement.work-item",
                allowedItem.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();

        var batch = await checker.ExistsBatchAsync(
            "workmanagement.work-item",
            [deniedItem.Id, allowedItem.Id],
            _tenantId,
            CancellationToken.None
        );
        batch.Should().BeEquivalentTo([allowedItem.Id]);
    }
}

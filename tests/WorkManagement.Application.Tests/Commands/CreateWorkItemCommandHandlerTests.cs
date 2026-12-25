using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Commands;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class CreateWorkItemCommandHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IWorkManagementUnitOfWork _unitOfWork =
        Substitute.For<IWorkManagementUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _entityExistence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly IUserReader _adminReader = Substitute.For<IUserReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateWorkItemCommandHandler _handler;

    public CreateWorkItemCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _handler = new CreateWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _entityTypes,
            _entityExistence,
            _adminReader,
            _customerAccountReader,
            _currentUser,
            _l,
            _featureChecker
        );
    }

    private static CreateWorkItemCommand ValidCommand(
        WorkItemStatus status = WorkItemStatus.Todo,
        string? ownerKey = null,
        Guid? assignedToId = null
    ) =>
        new(
            "Prepare training plan",
            "Draft the U12 plan",
            status,
            WorkItemPriority.Normal,
            null,
            ownerKey,
            ownerKey is null ? null : Guid.NewGuid(),
            assignedToId
        );

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenCreatedSuccessfully()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldStampCompletedAt_WhenCreatedTerminal()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(WorkItemStatus.Done), CancellationToken.None);

        captured!.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_ShouldValidateOwnerEntityTypeKey_AgainstRegistry()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _entityTypes.IsRegistered("contacts.person").Returns(false);

        var result = await _handler.Handle(
            ValidCommand(ownerKey: "contacts.person"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowRegisteredOwnerEntityTypeKey_WhenTheIdExists()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityExistence
            .ExistsAsync(
                "contacts.person",
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(
            ValidCommand(ownerKey: "contacts.person"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerEntityTypeKeyIsRegistered_ButIdDoesNotExist()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityExistence
            .ExistsAsync(
                "contacts.person",
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _l["workManagement.ownerEntityNotFound", Arg.Any<object>()].Returns("not found");

        var result = await _handler.Handle(
            ValidCommand(ownerKey: "contacts.person"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    // F-29: AssignedToId existence/tenant-ownership validation.

    [Fact]
    public async Task Handle_ShouldAssignAssignedToId_WhenAdminExistsInCallersTenant()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _adminReader
            .GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            ValidCommand(assignedToId: adminId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.AssignedToId.Should().Be(adminId);
        await _customerAccountReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignAssignedToId_WhenNotAdminButUserExistsInCallersTenant()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _adminReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(new CustomerAccountSummary(userId, tenantId, "user1", "user1@example.com"));

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            ValidCommand(assignedToId: userId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.AssignedToId.Should().Be(userId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAssignedToIdIsForeignOrNonExistent()
    {
        var tenantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _adminReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            ValidCommand(assignedToId: foreignId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // P0 supersedes the old "system-level creation (no tenant context) skips the
        // AssignedToId check" design: WorkItem has no documented "null = global/system
        // row" semantics (unlike CustomField), so a no-tenant caller must now be
        // rejected outright, before the AssignedToId cross-module lookup ever runs --
        // not silently allowed through with TenantId = null on the created row, which
        // BaseDbContext's global tenant filter would then expose to every tenant.
        _currentUser.TenantId.Returns((Guid?)null);
        var someId = Guid.NewGuid();

        var result = await _handler.Handle(
            ValidCommand(assignedToId: someId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _adminReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _customerAccountReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // P0 supersedes the old quota-bypass-for-global-tasks design (WorkManagement.md
    // §2): there is no more "global task" creation path. A no-tenant-context caller
    // is now rejected by the top-of-method guard before the quota block -- and
    // everything after it -- ever runs.

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_BeforeReachingQuotaCheck_WhenNoTenantContext()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _repository
            .DidNotReceive()
            .CountAsync(Arg.Any<Expression<Func<Entity, bool>>>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReplayExistingWorkItem_WhenIdempotencyKeyMatchesSamePayload()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        Entity? created = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => created = e), Arg.Any<CancellationToken>());
        _repository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => created != null && created.Id == ci.Arg<Guid>() ? created : null);

        var cmd = new CreateWorkItemCommand(
            "Prepare training plan",
            "Draft the U12 plan",
            WorkItemStatus.Todo,
            WorkItemPriority.Normal,
            null,
            null,
            null,
            null,
            "idem-workitem-001"
        );

        var first = await _handler.Handle(cmd, CancellationToken.None);
        var second = await _handler.Handle(cmd, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Should().Be(first.Value);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenIdempotencyKeyReusedWithMismatchedPayload()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        Entity? created = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => created = e), Arg.Any<CancellationToken>());
        _repository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => created != null && created.Id == ci.Arg<Guid>() ? created : null);

        var firstCmd = new CreateWorkItemCommand(
            "Prepare training plan",
            "Draft the U12 plan",
            WorkItemStatus.Todo,
            WorkItemPriority.Normal,
            null,
            null,
            null,
            null,
            "idem-workitem-002"
        );

        var mismatchedCmd = firstCmd with { Title = "Different title" };

        var first = await _handler.Handle(firstCmd, CancellationToken.None);
        var second = await _handler.Handle(mismatchedCmd, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeFalse();
        second.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}

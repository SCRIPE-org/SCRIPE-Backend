using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Queries;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class GetWorkItemByIdQueryHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetWorkItemByIdQueryHandler _handler;
    private static readonly Guid DefaultTenantId = Guid.NewGuid();

    public GetWorkItemByIdQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _currentUser.TenantId.Returns(DefaultTenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );
        _handler = new GetWorkItemByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var decryptedGuid = Guid.NewGuid();
        var query = new GetWorkItemByIdQuery(_codec.Encrypt(decryptedGuid));
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Task",
        };
        var expectedResponse = new WorkItemResponse(
            _ids.Encrypt(decryptedGuid),
            "Task",
            null,
            WorkManagement.Domain.Enums.WorkItemStatus.Todo,
            WorkManagement.Domain.Enums.WorkItemPriority.Normal,
            null,
            null,
            null,
            null,
            null,
            true,
            existingEntity.CreatedAt,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetWorkItemByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetWorkItemByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public void GetWorkItemByIdQuery_ShouldImplementIRequireFeature_ForWorkManagementEnabled()
    {
        var query = new GetWorkItemByIdQuery("encrypted-id");

        typeof(GetWorkItemByIdQuery).GetInterfaces().Should().Contain(typeof(IRequireFeature));
        ((object)query as IRequireFeature)?.RequiredFeatureName.Should().Be("WorkManagement.Enabled");
    }

    [Fact]
    public async Task FeatureCheckBehavior_ShouldDenyGetWorkItemById_WhenWorkManagementEnabledIsFalse()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "WorkManagement.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature not available");

        var behavior =
            new FeatureCheckBehavior<GetWorkItemByIdQuery, Result<WorkItemResponse>>(
                featureChecker,
                currentUser,
                localizer
            );

        var nextCalled = false;
        var result = await behavior.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            () =>
            {
                nextCalled = true;
                return Task.FromResult<Result<WorkItemResponse>>(
                    Error.NotFound(ErrorCodes.NotFound, "not found")
                );
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTargetsSystemLevelTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTargetsAnotherTenantsTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var tenantATask = new Entity
        {
            Id = decryptedGuid,
            TenantId = Guid.NewGuid(),
            Title = "Tenant A task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(tenantATask);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldAllowSuperAdmin_ToReadSystemLevelTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Global task");
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenViewScopeIsOwnAndEntityBelongsToAnotherActor()
    {
        var actorId = Guid.NewGuid();
        var otherActorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var colleagueTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Colleague task",
            CreatedBy = otherActorId,
            AssignedToId = otherActorId,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(colleagueTask);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.view"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenViewScopeIsOwnAndCallerIsCreator()
    {
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var ownCreatedTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Own created task",
            CreatedBy = actorId,
            AssignedToId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(ownCreatedTask);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.view"] = "own",
            }
        );

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Own created task");
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenViewScopeIsOwnAndCallerIsAssignee()
    {
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var ownAssignedTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Own assigned task",
            CreatedBy = Guid.NewGuid(),
            AssignedToId = actorId,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(ownAssignedTask);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.view"] = "own",
            }
        );

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Own assigned task");
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenViewScopeIsOwnAndCallerIdIsNull()
    {
        var decryptedGuid = Guid.NewGuid();
        var task = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Unowned task",
            CreatedBy = null,
            AssignedToId = null,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(task);
        _currentUser.Id.Returns((Guid?)null);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.view"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldExemptSuperAdmin_FromOwnScopeOnGetById()
    {
        var decryptedGuid = Guid.NewGuid();
        var otherActorTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Colleague task",
            CreatedBy = Guid.NewGuid(),
            AssignedToId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(otherActorTask);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.view"] = "own",
            }
        );

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Colleague task");
    }

    [Fact]
    public void GetWorkItemByIdQuery_ShouldNotImplementICacheable()
    {
        typeof(GetWorkItemByIdQuery).GetInterfaces().Should().NotContain(typeof(ICacheable));
    }

    [Fact]
    public async Task CachingBehavior_ShouldNotCacheGetWorkItemById_SoOwnScopeNarrowingTakesImmediateEffect()
    {
        var actorId = Guid.NewGuid();
        var otherActorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var encryptedId = _codec.Encrypt(decryptedGuid);
        var colleagueTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = DefaultTenantId,
            Title = "Colleague task",
            CreatedBy = otherActorId,
            AssignedToId = otherActorId,
        };

        var scopes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(scopes);
        _idEncryption.TryDecrypt(encryptedId).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(colleagueTask);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var cache = Substitute.For<ICacheService>();
        var behavior = new CachingBehavior<GetWorkItemByIdQuery, Result<WorkItemResponse>>(
            cache,
            _currentUser,
            NullLogger<CachingBehavior<GetWorkItemByIdQuery, Result<WorkItemResponse>>>.Instance
        );
        var query = new GetWorkItemByIdQuery(encryptedId);

        var firstResult = await behavior.Handle(
            query,
            () => _handler.Handle(query, CancellationToken.None),
            CancellationToken.None
        );

        firstResult.IsSuccess.Should().BeTrue();
        cache.ReceivedCalls().Should().BeEmpty();

        // Narrow scope to "own" without any cache invalidation — must immediately deny.
        scopes["work-items.view"] = "own";

        var secondResult = await behavior.Handle(
            query,
            () => _handler.Handle(query, CancellationToken.None),
            CancellationToken.None
        );

        secondResult.IsSuccess.Should().BeFalse();
        secondResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        cache.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantlessSuperAdminTargetsTenantOwnedTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var tenantTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = Guid.NewGuid(),
            Title = "Tenant A task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(tenantTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new GetWorkItemByIdQuery("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}

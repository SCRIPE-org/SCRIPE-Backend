using AstraFlow.Assertions;
using AstraFlow.Mediator;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class UpdateTenantPermissionsCommandHandlerTests
{
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IPermissionRepository _permissionRepository =
        Substitute.For<IPermissionRepository>();
    private readonly ITenantPermissionRepository _tenantPermissionRepository =
        Substitute.For<ITenantPermissionRepository>();
    private readonly IRolePermissionRepository _rolePermissionRepository =
        Substitute.For<IRolePermissionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly FakePublisher _publisher = new();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_RejectsTenantlessCallerBeforeReadingOrChangingTenantPermissions()
    {
        var tenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _idEncryption.TryDecrypt("tenant-token").Returns(tenantId);
        _currentUser.HasPermission("tenants.update").Returns(true);
        _currentUser.CanAccessTenant(tenantId).Returns(false);

        var result = await CreateHandler()
            .Handle(new UpdateTenantPermissionsCommand("tenant-token", []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _tenantRepository
            .DidNotReceive()
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>());
        await _tenantPermissionRepository
            .DidNotReceive()
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldBatchLoadPermissionsAndCollapseDuplicateTenantPermissionRows()
    {
        var tenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var requestedPermissionId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var removedPermissionId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var currentAdminId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var getByIdsBatches = new List<IReadOnlyList<Guid>>();
        IReadOnlyList<TenantPermission>? insertedPermissions = null;

        var requestedPermission = new Permission
        {
            Id = requestedPermissionId,
            Resource = "tenants",
            Action = "update",
        };
        var removedPermission = new Permission
        {
            Id = removedPermissionId,
            Resource = "roles",
            Action = "view",
        };

        _idEncryption.TryDecrypt("tenant-token").Returns(tenantId);
        _idEncryption.TryDecrypt("permission-token").Returns(requestedPermissionId);
        _currentUser.Id.Returns(currentAdminId);
        _currentUser.HasPermission("tenants.update").Returns(true);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _tenantRepository
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Acme",
                    Code = "ACME",
                }
            );
        _dataScopeService
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        _permissionRepository
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => getByIdsBatches.Add(ids.ToArray())),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var ids = call.Arg<IEnumerable<Guid>>().ToHashSet();
                if (ids.SetEquals([requestedPermissionId]))
                {
                    return new[] { requestedPermission };
                }

                if (ids.SetEquals([removedPermissionId]))
                {
                    return new[] { removedPermission };
                }

                return Array.Empty<Permission>();
            });
        _tenantPermissionRepository
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new List<TenantPermission>
                {
                    new() { TenantId = tenantId, PermissionId = removedPermissionId },
                }
            );
        _rolePermissionRepository
            .HardDeletePermissionsFromTenantRolesAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _tenantRepository
            .GetDirectChildIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        _tenantPermissionRepository
            .RemoveAllDirectAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(1);
        _tenantPermissionRepository
            .AddRangeAsync(
                Arg.Do<IEnumerable<TenantPermission>>(permissions =>
                    insertedPermissions = permissions.ToArray()
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );
        _auditService
            .LogSecurityEventAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var handler = CreateHandler();

        var result = await handler.Handle(
            new UpdateTenantPermissionsCommand(
                "tenant-token",
                ["permission-token", "permission-token"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        getByIdsBatches
            .Should()
            .BeEquivalentTo(
                new[] { new[] { requestedPermissionId }, new[] { removedPermissionId } }
            );
        insertedPermissions.Should().ContainSingle();
        insertedPermissions![0].TenantId.Should().Be(tenantId);
        insertedPermissions[0].PermissionId.Should().Be(requestedPermissionId);
        await _permissionRepository.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
        await _tenantPermissionRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<TenantPermission>(), Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateAll();
        _publisher.Notifications.ShouldHavePublished<
            DomainEventNotification<TenantPermissionsChangedEvent>
        >();
        var recorded = _publisher.Notifications.SinglePublished<
            DomainEventNotification<TenantPermissionsChangedEvent>
        >();
        var notification =
            (DomainEventNotification<TenantPermissionsChangedEvent>)recorded.Notification;
        notification.Event.AddedPermissions.Should().BeEquivalentTo(["tenants.update"]);
        notification.Event.RemovedPermissions.Should().BeEquivalentTo(["roles.view"]);
        notification.Event.ChangedByAdminId.Should().Be(currentAdminId);
    }

    private UpdateTenantPermissionsCommandHandler CreateHandler()
    {
        return new UpdateTenantPermissionsCommandHandler(
            _tenantRepository,
            _permissionRepository,
            _tenantPermissionRepository,
            _rolePermissionRepository,
            _idEncryption,
            _unitOfWork,
            _dataScopeService,
            _currentUser,
            _auditService,
            _permissionCache,
            _publisher,
            _localizer
        );
    }
}

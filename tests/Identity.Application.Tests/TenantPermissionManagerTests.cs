using AstraFlow.Assertions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Regression coverage for the PlatformOnly permission-grant exclusion. A tenant's own edition
/// can set a feature flag like Entitlements.Billing.Enabled to "true" for entirely legitimate
/// self-service reasons, but permissions tagged PlatformOnly (the platform billing dashboard,
/// cross-tenant subscription management, the platform's own CRM, etc.) must never be granted to
/// that tenant's role pool no matter what feature flags are set — see Permission.PlatformOnly.
/// </summary>
public sealed class TenantPermissionManagerTests
{
    private readonly ITenantPermissionRepository _tenantPermRepo =
        Substitute.For<ITenantPermissionRepository>();
    private readonly IPermissionRepository _permissionRepo =
        Substitute.For<IPermissionRepository>();
    private readonly IRolePermissionRepository _rolePermissionRepo =
        Substitute.For<IRolePermissionRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ILogger<TenantPermissionManager> _logger = Substitute.For<
        ILogger<TenantPermissionManager>
    >();
    private readonly TenantPermissionManager _manager;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _platformOnlyPermId = Guid.NewGuid();
    private readonly Guid _tenantSelfServicePermId = Guid.NewGuid();

    public TenantPermissionManagerTests()
    {
        _manager = new TenantPermissionManager(
            _tenantPermRepo,
            _permissionRepo,
            _rolePermissionRepo,
            _unitOfWork,
            _logger
        );

        // Both permissions belong to an enabled module and both their RequiredFeature flags
        // are "true" for this tenant — the only thing distinguishing them is PlatformOnly.
        _permissionRepo
            .GetByModulesWithFeaturesAsync(
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<(Guid Id, string? RequiredFeature, bool PlatformOnly)>
                {
                    (_platformOnlyPermId, "Entitlements.Billing.Enabled", true),
                    (_tenantSelfServicePermId, "Entitlements.TenantPlans.Enabled", false),
                }
            );
        _permissionRepo
            .GetAllModuleTaggedIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _platformOnlyPermId, _tenantSelfServicePermId });
        _tenantPermRepo
            .GetPermissionIdsForTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());
        _tenantPermRepo
            .GetAllIncludingDeletedAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantPermission>());
    }

    [Fact]
    public async Task SyncPermissionsForModulesAsync_ShouldNeverGrant_APlatformOnlyPermission_EvenWhenItsRequiredFeatureIsTrue()
    {
        var effectiveFeatures = new Dictionary<string, string>
        {
            ["Entitlements.Billing.Enabled"] = "true",
            ["Entitlements.TenantPlans.Enabled"] = "true",
        };
        List<TenantPermission>? added = null;
        await _tenantPermRepo.AddRangeAsync(
            Arg.Do<IEnumerable<TenantPermission>>(perms => added = perms.ToList()),
            Arg.Any<CancellationToken>()
        );

        await _manager.SyncPermissionsForModulesAsync(
            _tenantId,
            ["Entitlements"],
            effectiveFeatures,
            _adminId,
            CancellationToken.None
        );

        added.Should().NotBeNull();
        added!.Select(p => p.PermissionId).Should().NotContain(_platformOnlyPermId);
    }

    [Fact]
    public async Task SyncPermissionsForModulesAsync_ShouldStillGrant_ATenantSelfServicePermission_WhenItsRequiredFeatureIsTrue()
    {
        var effectiveFeatures = new Dictionary<string, string>
        {
            ["Entitlements.Billing.Enabled"] = "true",
            ["Entitlements.TenantPlans.Enabled"] = "true",
        };
        List<TenantPermission>? added = null;
        await _tenantPermRepo.AddRangeAsync(
            Arg.Do<IEnumerable<TenantPermission>>(perms => added = perms.ToList()),
            Arg.Any<CancellationToken>()
        );

        await _manager.SyncPermissionsForModulesAsync(
            _tenantId,
            ["Entitlements"],
            effectiveFeatures,
            _adminId,
            CancellationToken.None
        );

        added.Should().NotBeNull();
        added!.Select(p => p.PermissionId).Should().Contain(_tenantSelfServicePermId);
    }

    [Fact]
    public async Task SyncBundlePermissionsAsync_ShouldNeverGrant_APlatformOnlyPermission_EvenIfItsCodeIsInTheBundlesGrantList()
    {
        _permissionRepo
            .GetIdsByCodesAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _platformOnlyPermId, _tenantSelfServicePermId });
        _permissionRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Permission>
                {
                    new()
                    {
                        Id = _platformOnlyPermId,
                        Resource = "billing",
                        Action = "manage",
                        PlatformOnly = true,
                    },
                    new()
                    {
                        Id = _tenantSelfServicePermId,
                        Resource = "tenant_plans",
                        Action = "view",
                        PlatformOnly = false,
                    },
                }
            );
        List<TenantPermission>? added = null;
        await _tenantPermRepo.AddRangeAsync(
            Arg.Do<IEnumerable<TenantPermission>>(perms => added = perms.ToList()),
            Arg.Any<CancellationToken>()
        );

        await _manager.SyncBundlePermissionsAsync(
            _tenantId,
            new HashSet<string> { "billing.manage", "tenant_plans.view" },
            new HashSet<string>(),
            _adminId,
            CancellationToken.None
        );

        added.Should().NotBeNull();
        added!.Select(p => p.PermissionId).Should().NotContain(_platformOnlyPermId);
        added.Select(p => p.PermissionId).Should().Contain(_tenantSelfServicePermId);
    }

    [Fact]
    public async Task SyncPermissionsForModulesAsync_ShouldPreserveTenantRoleAssignments_WhenPermissionsAreRevoked()
    {
        // Setup: tenant currently has tenantSelfServicePermId in capability pool
        _tenantPermRepo
            .GetPermissionIdsForTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantSelfServicePermId });

        // Module sync without that module or feature => target is empty, so tenantSelfServicePermId is in toRemove
        var effectiveFeatures = new Dictionary<string, string>();

        await _manager.SyncPermissionsForModulesAsync(
            _tenantId,
            ["Entitlements"],
            effectiveFeatures,
            _adminId,
            CancellationToken.None
        );

        // 1. Must remove from tenant capability pool
        await _tenantPermRepo
            .Received(1)
            .HardDeletePermissionsFromTenantsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(_tenantId)),
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(_tenantSelfServicePermId)),
                Arg.Any<CancellationToken>()
            );

        // 2. Must NOT destroy configured role assignments (role configurations are preserved across downgrades)
        await _rolePermissionRepo
            .DidNotReceiveWithAnyArgs()
            .HardDeletePermissionsFromTenantRolesAsync(default!, default!, default);
    }

    [Fact]
    public async Task SyncBundlePermissionsAsync_ShouldPreserveTenantRoleAssignments_WhenBundleDenied()
    {
        _tenantPermRepo
            .GetPermissionIdsForTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantSelfServicePermId });

        _permissionRepo
            .GetIdsByCodesAsync(Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>())
            .Returns([_tenantSelfServicePermId]);

        await _manager.SyncBundlePermissionsAsync(
            _tenantId,
            new HashSet<string>(),
            new HashSet<string> { "tenants.self_service" },
            _adminId,
            CancellationToken.None
        );

        await _tenantPermRepo
            .Received(1)
            .HardDeletePermissionsFromTenantsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(_tenantId)),
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(_tenantSelfServicePermId)),
                Arg.Any<CancellationToken>()
            );

        await _rolePermissionRepo
            .DidNotReceiveWithAnyArgs()
            .HardDeletePermissionsFromTenantRolesAsync(default!, default!, default);
    }
}

using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Security;

/// <summary>
/// Verifies fail-closed branch operational scope enforcement across <see cref="HrmsBranchScopeHelper"/>
/// and OrganizationCore department queries, including removal of blanket SuperAdmin branch-scope bypasses.
/// </summary>
public sealed class HrmsBranchScopeFailClosedTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedBranchId = Guid.NewGuid();
    private readonly Guid _forbiddenBranchId = Guid.NewGuid();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public HrmsBranchScopeFailClosedTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                return
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                    ? g
                    : null;
            });

        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));

        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _allowedBranchId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _forbiddenBranchId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _scopeResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { _allowedBranchId });
    }

    private ICurrentUser CreateUser(
        bool isSuperAdmin = false,
        bool isSystemProtectedAdmin = false,
        bool hasOverridePermission = false
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSuperAdmin.Returns(isSuperAdmin);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        user.HasPermission(HrmsBranchScopeHelper.BranchOverridePermission)
            .Returns(hasOverridePermission);
        return user;
    }

    [Fact]
    public async Task CanAccessExplicitBranchAsync_WhenScopeResolverIsNull_FailsClosedEvenForSuperAdminOrProtectedAdmin()
    {
        var superAdmin = CreateUser(isSuperAdmin: true);
        var protectedAdmin = CreateUser(isSuperAdmin: true, isSystemProtectedAdmin: true);

        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                null,
                superAdmin,
                _allowedBranchId,
                CancellationToken.None
            )
        );
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                null,
                protectedAdmin,
                _allowedBranchId,
                CancellationToken.None
            )
        );
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                null,
                null,
                _allowedBranchId,
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task ResolveAccessibleBranchesAndListFilter_WhenScopeResolverIsNull_FailClosed()
    {
        var superAdmin = CreateUser(isSuperAdmin: true);

        var branches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
            null,
            superAdmin,
            new[] { _allowedBranchId, _forbiddenBranchId },
            CancellationToken.None
        );
        Assert.NotNull(branches);
        Assert.Empty(branches!);

        var (shortCircuitEmpty, allowedIds, postFilterFallback) =
            await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                null,
                superAdmin,
                _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _allowedBranchId }),
                CancellationToken.None
            );
        Assert.True(shortCircuitEmpty);
        Assert.NotNull(allowedIds);
        Assert.Empty(allowedIds!);
        Assert.False(postFilterFallback);
    }

    [Fact]
    public async Task SuperAdmin_WithoutOverrideOrGrant_DoesNotBypassBranchScope()
    {
        var superAdmin = CreateUser(isSuperAdmin: true, isSystemProtectedAdmin: false);

        Assert.False(HrmsBranchScopeHelper.IsTenantWideBypass(superAdmin));
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                superAdmin,
                _forbiddenBranchId,
                CancellationToken.None
            )
        );
        Assert.True(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                superAdmin,
                _allowedBranchId,
                CancellationToken.None
            )
        );

        var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
            _scopeResolver,
            superAdmin,
            new[] { _allowedBranchId, _forbiddenBranchId },
            CancellationToken.None
        );
        Assert.NotNull(allowed);
        Assert.Single(allowed!);
        Assert.Contains(_allowedBranchId, allowed!);
        Assert.DoesNotContain(_forbiddenBranchId, allowed!);
    }

    [Fact]
    public async Task SystemProtectedAdmin_WithActiveScopeResolver_RetainsUnrestrictedScope()
    {
        var protectedAdmin = CreateUser(isSuperAdmin: true, isSystemProtectedAdmin: true);

        Assert.True(HrmsBranchScopeHelper.IsTenantWideBypass(protectedAdmin));
        Assert.True(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                protectedAdmin,
                _forbiddenBranchId,
                CancellationToken.None
            )
        );
        Assert.Null(
            await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                protectedAdmin,
                new[] { _allowedBranchId, _forbiddenBranchId },
                CancellationToken.None
            )
        );
    }
}

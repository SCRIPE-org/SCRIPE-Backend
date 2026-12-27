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
/// and OrganizationCore department queries, including removal of blanket SuperUser branch-scope bypasses.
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
        bool isSuperUser = false,
        bool isSystemProtectedUser = false,
        bool hasOverridePermission = false
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSuperUser.Returns(isSuperUser);
        user.IsSystemProtectedUser.Returns(isSystemProtectedUser);
        user.HasPermission(HrmsBranchScopeHelper.BranchOverridePermission)
            .Returns(hasOverridePermission);
        return user;
    }

    [Fact]
    public async Task CanAccessExplicitBranchAsync_WhenScopeResolverIsNull_FailsClosedEvenForSuperUserOrProtectedUser()
    {
        var superUser = CreateUser(isSuperUser: true);
        var protectedUser = CreateUser(isSuperUser: true, isSystemProtectedUser: true);

        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                null,
                superUser,
                _allowedBranchId,
                CancellationToken.None
            )
        );
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                null,
                protectedUser,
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
        var superUser = CreateUser(isSuperUser: true);

        var branches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
            null,
            superUser,
            new[] { _allowedBranchId, _forbiddenBranchId },
            CancellationToken.None
        );
        Assert.NotNull(branches);
        Assert.Empty(branches!);

        var (shortCircuitEmpty, allowedIds, postFilterFallback) =
            await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                null,
                superUser,
                _ => Task.FromResult<IReadOnlyList<Guid>?>(new[] { _allowedBranchId }),
                CancellationToken.None
            );
        Assert.True(shortCircuitEmpty);
        Assert.NotNull(allowedIds);
        Assert.Empty(allowedIds!);
        Assert.False(postFilterFallback);
    }

    [Fact]
    public async Task SuperUser_WithoutOverrideOrGrant_DoesNotBypassBranchScope()
    {
        var superUser = CreateUser(isSuperUser: true, isSystemProtectedUser: false);

        Assert.False(HrmsBranchScopeHelper.IsTenantWideBypass(superUser));
        Assert.False(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                superUser,
                _forbiddenBranchId,
                CancellationToken.None
            )
        );
        Assert.True(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                superUser,
                _allowedBranchId,
                CancellationToken.None
            )
        );

        var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
            _scopeResolver,
            superUser,
            new[] { _allowedBranchId, _forbiddenBranchId },
            CancellationToken.None
        );
        Assert.NotNull(allowed);
        Assert.Single(allowed!);
        Assert.Contains(_allowedBranchId, allowed!);
        Assert.DoesNotContain(_forbiddenBranchId, allowed!);
    }

    [Fact]
    public async Task SystemProtectedUser_WithActiveScopeResolver_RetainsUnrestrictedScope()
    {
        var protectedUser = CreateUser(isSuperUser: true, isSystemProtectedUser: true);

        Assert.True(HrmsBranchScopeHelper.IsTenantWideBypass(protectedUser));
        Assert.True(
            await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                protectedUser,
                _forbiddenBranchId,
                CancellationToken.None
            )
        );
        Assert.Null(
            await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                protectedUser,
                new[] { _allowedBranchId, _forbiddenBranchId },
                CancellationToken.None
            )
        );
    }
}

using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// The target-privilege ceiling on impersonation — the fix for the P0 in
/// `reports/SCRIPE_Impersonation_FLS_Bypass_Finding.md`.
///
/// No test file existed for this handler before. The bypass it closes was reachable
/// with one API call: impersonation minted a token for the target and checked only
/// that the target existed, sat in the caller's tenant, and was active — never that
/// the target was no more privileged than the caller. So a tenant admin restricted
/// from `salary` could impersonate an unrestricted colleague and read it, defeating
/// role-level, group-level and custom-field restrictions at once.
///
/// The two axes are INDEPENDENT and are tested independently, because that is the
/// part a single combined check would get wrong: two admins can hold an identical
/// permission set while one is restricted from a field and the other is not. A
/// permissions-only ceiling passes that case, and it is precisely the scenario the
/// finding describes.
///
/// What is NOT changed, and is asserted as such: the effective-identity model. During
/// a permitted impersonation the cache is still primed with the TARGET's data, because
/// every authorization surface resolves from the impersonated id.
/// </summary>
public sealed class ImpersonateAdminCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokens =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAdminSecurityService _securityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ISubscriptionStatusProvider _subscriptions =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private static readonly Guid TargetId = Guid.NewGuid();
    private const string EncryptedTargetId = "target-token";

    // The handler's own null-tenant ownership guard (immediately above the target-privilege
    // ceiling this file exists to test) now refuses a caller with no tenant claim unless
    // IsSystemProtectedAdmin is true. This file used to arrange a null caller TenantId
    // deliberately, on the reasoning that the same-tenant IDOR gate "is not the thing under
    // test here" -- true under the OLD buggy guard, where null == null trivially matched, but
    // now a null-tenant, non-system-protected caller is refused before the ceiling is ever
    // reached. Giving the caller and the target the SAME real TenantId achieves the original
    // intent correctly: it takes the ownership guard's TenantId.HasValue branch with no
    // mismatch, so the null-tenant/IsSystemProtectedAdmin branch is never consulted at all,
    // and the ceiling comparisons below remain the only thing each test is actually proving.
    private static readonly Guid TenantA = Guid.NewGuid();

    private ImpersonateUserCommandHandler CreateHandler() =>
        new(
            _adminRepository,
            _refreshTokens,
            _jwtService,
            _idEncryption,
            _auditService,
            _currentUser,
            _securityService,
            _permissionCache,
            _unitOfWork,
            _subscriptions,
            _l
        );

    /// <param name="callerPermissions">What the impersonator holds.</param>
    /// <param name="targetPermissions">What the target holds.</param>
    /// <param name="callerRestrictions">Fields the impersonator may not see.</param>
    /// <param name="targetRestrictions">Fields the target may not see.</param>
    private void Arrange(
        string[] callerPermissions,
        string[] targetPermissions,
        Dictionary<string, List<string>>? callerRestrictions = null,
        Dictionary<string, List<string>>? targetRestrictions = null,
        bool targetIsSuperAdmin = false,
        bool callerIsSuperAdmin = false,
        bool callerIsSystemProtected = false
    )
    {
        var target = new global::Identity.Domain.Entities.User
        {
            Id = TargetId,
            Username = "target",
            Email = "target@example.com",
            IsActive = true,
            IsAccountActivated = true,
            IsSuperAdmin = targetIsSuperAdmin,
            TenantId = TenantA,
        };

        _idEncryption.TryDecrypt(EncryptedTargetId).Returns(TargetId);
        _adminRepository.GetWithRolesAsync(TargetId, Arg.Any<CancellationToken>()).Returns(target);
        // Same real tenant on both sides, so the ownership guard's TenantId.HasValue branch
        // takes the no-mismatch path and the same-tenant IDOR gate is not the thing under test
        // here -- see the class-level comment on TenantA.
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.Username.Returns("impersonator");
        _currentUser.Permissions.Returns(callerPermissions);
        _currentUser.IsSuperAdmin.Returns(callerIsSuperAdmin);
        _currentUser.IsSystemProtectedAdmin.Returns(callerIsSystemProtected);
        _currentUser.RestrictedFields.Returns(
            callerRestrictions ?? new Dictionary<string, List<string>>()
        );

        _securityService
            .ExtractTokenData(target)
            .Returns(
                new TokenGenerationModel(
                    Roles: new List<string>(),
                    Permissions: targetPermissions.ToList(),
                    TenantId: null,
                    HierarchyPath: null,
                    RestrictedFields: targetRestrictions ?? new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );

        _jwtService
            .GenerateAdminToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<Guid?>()
            )
            .Returns("access-token");
        _jwtService.GenerateRefreshToken().Returns("refresh-token");
    }

    private Task<Result<TokenResponse>> Act() =>
        CreateHandler()
            .Handle(new ImpersonateUserCommand(EncryptedTargetId), CancellationToken.None);

    // ── The bypass itself ────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheTargetIsLessRestrictedThanTheCaller()
    {
        // THE RECORDED P0. Identical permissions, so a permissions-only ceiling would
        // let this through — the caller is restricted from `salary`, the target is not,
        // and impersonating them reads it.
        Arrange(
            callerPermissions: ["person-profiles.view"],
            targetPermissions: ["person-profiles.view"],
            callerRestrictions: new() { ["person-profiles"] = ["salary"] },
            targetRestrictions: new()
        );

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
        // Nothing was primed and no token minted — the refusal precedes every effect.
        _permissionCache.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        await _refreshTokens.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheTargetHoldsAPermissionTheCallerLacks()
    {
        Arrange(
            callerPermissions: ["person-profiles.view"],
            targetPermissions: ["person-profiles.view", "users.delete"]
        );

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenANonSuperAdminTargetsASuperAdmin()
    {
        // Checked independently of the permission comparison: if a super admin's role
        // grants were ever incomplete, the set comparison could pass while this
        // obviously must not.
        Arrange(
            callerPermissions: ["users.impersonate"],
            targetPermissions: [],
            targetIsSuperAdmin: true,
            callerIsSuperAdmin: false
        );

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheCallerIsRestrictedOnAResourceTheTargetHasNoEntryFor()
    {
        // A missing dictionary entry means "no restrictions on that resource", which is
        // strictly less restricted — not equivalent. Asserted because treating absent
        // as equal would reopen the bypass for every resource the target simply has no
        // row for, which is the common case.
        Arrange(
            callerPermissions: ["employees.view"],
            targetPermissions: ["employees.view"],
            callerRestrictions: new() { ["employees"] = ["nationalId"] },
            targetRestrictions: new() { ["users"] = ["email"] }
        );

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    // ── What must keep working ───────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldAllow_WhenTheTargetIsEquallyRestrictedAndNoBroaderInPermissions()
    {
        Arrange(
            callerPermissions: ["person-profiles.view", "users.impersonate"],
            targetPermissions: ["person-profiles.view"],
            callerRestrictions: new() { ["person-profiles"] = ["salary"] },
            targetRestrictions: new() { ["person-profiles"] = ["salary"] }
        );

        var result = await Act();

        result.IsSuccess.Should().BeTrue();
        // The effective-identity model is unchanged: the cache is primed with the
        // TARGET's data, not the caller's, because every authorization surface resolves
        // from the impersonated id.
        _permissionCache
            .Received(1)
            .PrimeCache(
                TargetId,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyDictionary<string, List<string>>>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<bool>()
            );
    }

    [Fact]
    public async Task Handle_ShouldAllow_WhenTheTargetIsMoreRestrictedThanTheCaller()
    {
        // Impersonating DOWN is the legitimate use, and the ceiling must not block it.
        Arrange(
            callerPermissions: ["employees.view", "users.impersonate"],
            targetPermissions: ["employees.view"],
            callerRestrictions: new(),
            targetRestrictions: new() { ["employees"] = ["salary"] }
        );

        var result = await Act();

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldAllow_WhenRestrictionsMatchInADifferentCase()
    {
        // These names are typed by hand, and every other comparison of them in the
        // product is OrdinalIgnoreCase. A case-sensitive ceiling would refuse a
        // legitimate impersonation between two equally-restricted admins.
        Arrange(
            callerPermissions: ["employees.view", "users.impersonate"],
            targetPermissions: ["employees.view"],
            callerRestrictions: new() { ["employees"] = ["Salary"] },
            targetRestrictions: new() { ["employees"] = ["salary"] }
        );

        var result = await Act();

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldAllow_TheSystemProtectedAdminToImpersonateAnyone()
    {
        // Break-glass. The exemption matters most in the degraded case this arranges:
        // the caller's own permission list is EMPTY, which without the exemption would
        // fail closed and lock the one account that exists to recover from that.
        Arrange(
            callerPermissions: [],
            targetPermissions: ["users.delete", "system.impersonate"],
            callerRestrictions: new() { ["employees"] = ["salary"] },
            targetRestrictions: new(),
            targetIsSuperAdmin: true,
            callerIsSystemProtected: true
        );

        var result = await Act();

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldStillRefuseAnInactiveTarget_AndBeforeTheCeilingIsConsulted()
    {
        // Pre-existing gate, kept: the ceiling is additive and must not have displaced it.
        Arrange(callerPermissions: ["users.impersonate"], targetPermissions: []);
        var inactive = new global::Identity.Domain.Entities.User
        {
            Id = TargetId,
            Username = "target",
            Email = "target@example.com",
            IsActive = false,
            TenantId = TenantA,
        };
        _adminRepository
            .GetWithRolesAsync(TargetId, Arg.Any<CancellationToken>())
            .Returns(inactive);

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AdminCannotImpersonate);
    }

    [Fact]
    public async Task Handle_PersonalAccessTokenCaller_RefusesBeforeResolvingTargetOrMintingTokens()
    {
        Arrange(
            callerPermissions: ["users.impersonate"],
            targetPermissions: [],
            callerIsSuperAdmin: true,
            callerIsSystemProtected: true
        );
        _currentUser.IsPersonalAccessToken.Returns(true);

        var result = await Act();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
        _jwtService
            .DidNotReceiveWithAnyArgs()
            .GenerateAdminToken(default, default!, default, default, default, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}

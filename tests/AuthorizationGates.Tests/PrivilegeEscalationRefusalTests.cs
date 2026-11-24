using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;
using Admin = Identity.Domain.Entities.Admin;
using Role = Identity.Domain.Entities.Role;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the two handlers that can hand a caller more authority than it started
/// with. These are the highest-stakes gates in the codebase: everything else refuses an action,
/// while these two refuse an <i>identity change</i>. Get one wrong and every other permission
/// check in the system is answering questions about the wrong principal.
///
/// <list type="bullet">
///   <item><description>
///     <c>ImpersonateAdminCommandHandler</c> mints a token for the target admin, so for the
///     duration of the session permissions, scopes and field-level security all resolve to the
///     target's set. That effective-identity model is only a boundary if a caller cannot pick an
///     identity more privileged than its own -- which is precisely what the target-privilege
///     ceiling enforces, and precisely what nothing tested.
///   </description></item>
///   <item><description>
///     <c>AssignRoleToAdminCommandHandler</c> is the durable version of the same risk: granting a
///     role is granting its permissions permanently, to someone else, and the caller could
///     otherwise grant more than it holds.
///   </description></item>
/// </list>
///
/// <para>
/// <b>The vacuity risk here is unusually high, so the assertions are on the error code.</b> Both
/// handlers have several refusals, and the privilege-escalation ones carry their own dedicated
/// codes -- <c>ErrorCodes.PermissionEscalation</c> and <c>ErrorCodes.RoleInsufficientPriority</c> --
/// which are distinct from the generic <c>ErrorCodes.Forbidden</c> both also return elsewhere.
/// Asserting the specific code is what distinguishes "the escalation guard fired" from "something
/// refused", and only the former is evidence.
/// </para>
/// </summary>
public sealed class PrivilegeEscalationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TargetId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Impersonation: the target-privilege ceiling ─────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ImpersonateAdminCommandHandler),
        "a non-Super-Admin may not impersonate a Super Admin"
    )]
    public async Task Impersonate_ShouldRefuse_WhenTheTargetIsASuperAdminAndTheCallerIsNot()
    {
        var target = new Admin
        {
            Id = TargetId,
            TenantId = TenantA,
            IsActive = true,
            IsAccountActivated = true,
            IsSuperAdmin = true,
            Email = "target@example.test",
            Username = "target",
            PasswordHash = "x",
        };

        // Same tenant and the target is active, so the IDOR mask and the inactive check both pass
        // and the ceiling is the only thing left that can refuse.
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);

        var (handler, permissionCache) = BuildImpersonateHandler(
            caller,
            target,
            TokenDataFor(target)
        );

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);

        // No token was minted and no permission cache was primed for the target. A refusal that
        // still primed the cache would leave the target's permissions loaded under the caller's
        // session -- the status code alone cannot see that.
        permissionCache.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ImpersonateAdminCommandHandler),
        "the target may hold no permission the caller lacks"
    )]
    public async Task Impersonate_ShouldRefuse_WhenTheTargetHoldsAPermissionTheCallerLacks()
    {
        var target = ActiveTargetInTenantA();

        // Neither is a Super Admin, so check (1) passes and only the permission comparison can
        // refuse. The caller holds a real permission set -- just not this one.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.view", "admins.update");

        var tokenData = TokenDataFor(
            target,
            permissions: ["admins.view", "admins.update", "admins.delete"]
        );
        var (handler, _) = BuildImpersonateHandler(caller, target, tokenData);

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ImpersonateAdminCommandHandler),
        "the target must be at least as field-restricted as the caller"
    )]
    public async Task Impersonate_ShouldRefuse_WhenTheCallerIsFieldRestrictedAndTheTargetIsNot()
    {
        // The subtle axis, and the one the original finding was about: two admins can hold an
        // identical permission set while one is restricted from reading `salary` and the other is
        // not. Checks (1) and (2) both pass here, so only the field-restriction comparison can
        // refuse -- and without it, impersonation is a one-call read of the restricted field.
        var target = ActiveTargetInTenantA();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.view")
            .WithRestrictedFields("admins", "salary");

        var tokenData = TokenDataFor(target, permissions: ["admins.view"], restrictedFields: []);

        var (handler, _) = BuildImpersonateHandler(caller, target, tokenData);

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task Impersonate_ShouldReachPastTheCeiling_ForAnEquallyRestrictedTargetWithNoExtraPermissions()
    {
        // The positive control the three refusals need. Without it, a ceiling rewritten to refuse
        // unconditionally would satisfy every test above while making impersonation permanently
        // unusable -- a refusal test that cannot tell a working gate from a broken feature.
        var target = ActiveTargetInTenantA();

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.view")
            .WithRestrictedFields("admins", "salary");

        var tokenData = TokenDataFor(
            target,
            permissions: ["admins.view"],
            restrictedFields: new Dictionary<string, List<string>> { ["admins"] = ["salary"] }
        );

        var (handler, permissionCache) = BuildImpersonateHandler(caller, target, tokenData);

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        // Past the ceiling. Whether the rest of the flow succeeds depends on substitutes that
        // return nothing useful, so the assertion is the absence of the escalation refusal plus
        // the observable fact that the handler carried on into cache priming.
        result.Error?.Code.Should().NotBe(ErrorCodes.PermissionEscalation);
        permissionCache.ReceivedCalls().Should().NotBeEmpty();
    }

    [Fact]
    public async Task Impersonate_ShouldReachPastTheCeiling_ForTheSystemProtectedAdmin()
    {
        // The documented exemption. It is worth pinning because it is the one caller for whom
        // every check below is skipped, so a bug that inverted the exemption would lock out the
        // break-glass identity rather than opening a hole -- and nothing else would notice.
        var target = new Admin
        {
            Id = TargetId,
            TenantId = TenantA,
            IsActive = true,
            IsAccountActivated = true,
            IsSuperAdmin = true,
            Email = "target@example.test",
            Username = "target",
            PasswordHash = "x",
        };

        var systemAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .ForTenant(TenantA);

        var (handler, permissionCache) = BuildImpersonateHandler(
            systemAdmin,
            target,
            TokenDataFor(target, permissions: ["everything.everywhere"])
        );

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        result.Error?.Code.Should().NotBe(ErrorCodes.PermissionEscalation);
        permissionCache.ReceivedCalls().Should().NotBeEmpty();
    }

    // ── Role assignment: the priority ceiling ───────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(AssignRoleToAdminCommandHandler),
        "a caller may not assign a role at or above its own best role priority"
    )]
    public async Task AssignRole_ShouldRefuse_WhenTheRoleOutranksTheCallersOwnBestPriority()
    {
        // The caller holds no roles at all, so its best priority is the weakest possible and every
        // role outranks it. Lower priority number means higher privilege, so this is the ceiling
        // firing at its widest -- and a caller with no roles assigning any role is exactly the
        // escalation the check exists to stop.
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Code = "TENANT_MANAGER",
            NameEn = "Tenant Manager",
            NameAr = "مدير",
            TenantId = null,
            Priority = 10,
        };

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("admins.assign_role");

        var (handler, unitOfWork) = BuildAssignRoleHandler(
            caller,
            TargetAdmin(),
            role,
            callerWithRoles: null
        );

        var result = await handler.Handle(
            new AssignRoleToAdminCommand(TargetId.ToString(), role.Id.ToString(), null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();

        // Its own code, not the generic Forbidden this handler also returns for the protected-role
        // rule. Without pinning it, deleting the priority ceiling would leave this test green as
        // soon as any other refusal fired.
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignRole_ShouldReachPastThePriorityCeiling_ForTheSystemProtectedAdmin()
    {
        // The exemption, same shape as impersonation's. The whole escalation block is skipped for
        // the system protected admin, so this is the positive control that separates "the ceiling
        // works" from "this handler refuses everyone".
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Code = "TENANT_MANAGER",
            NameEn = "Tenant Manager",
            NameAr = "مدير",
            TenantId = null,
            Priority = 10,
        };

        var systemAdmin = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .ForTenant(TenantA);

        var (handler, _) = BuildAssignRoleHandler(
            systemAdmin,
            TargetAdmin(),
            role,
            callerWithRoles: null
        );

        var result = await handler.Handle(
            new AssignRoleToAdminCommand(TargetId.ToString(), role.Id.ToString(), null),
            CancellationToken.None
        );

        result.Error?.Code.Should().NotBe(ErrorCodes.RoleInsufficientPriority);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ImpersonateAdminCommandHandler),
        "Personal Access Token callers cannot impersonate admins even when SystemProtectedAdmin is set"
    )]
    public async Task Impersonate_ShouldRefuse_WhenCallerUsesPersonalAccessToken()
    {
        var target = ActiveTargetInTenantA();
        var patCaller = Substitute.For<ICurrentUser>();
        patCaller.IsAuthenticated.Returns(true);
        patCaller.IsSystemProtectedAdmin.Returns(true);
        patCaller.IsPersonalAccessToken.Returns(true);
        patCaller.Id.Returns(CallerId);
        patCaller.TenantId.Returns(TenantA);
        patCaller.HasPermission(Arg.Any<string>()).Returns(true);

        var (handler, _) = BuildImpersonateHandler(patCaller, target, TokenDataFor(target));

        var result = await handler.Handle(
            new ImpersonateAdminCommand(TargetId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────

    private static Admin ActiveTargetInTenantA() =>
        new()
        {
            Id = TargetId,
            TenantId = TenantA,
            IsActive = true,
            IsAccountActivated = true,
            IsSuperAdmin = false,
            Email = "target@example.test",
            Username = "target",
            PasswordHash = "x",
        };

    private static Admin TargetAdmin() =>
        new()
        {
            Id = TargetId,
            TenantId = TenantA,
            IsActive = true,
            IsAccountActivated = true,
            Email = "target@example.test",
            Username = "target",
            PasswordHash = "x",
        };

    /// <summary>
    /// The token data <c>IAdminSecurityService</c> would extract for <paramref name="target"/>.
    /// Substituted rather than derived from the entity graph: the ceiling compares the caller
    /// against exactly this model, so building it directly is what lets each of the three checks
    /// be isolated one at a time.
    /// </summary>
    private static TokenGenerationModel TokenDataFor(
        Admin target,
        List<string>? permissions = null,
        Dictionary<string, List<string>>? restrictedFields = null
    ) =>
        new(
            Roles: [],
            Permissions: permissions ?? [],
            TenantId: target.TenantId,
            HierarchyPath: null,
            RestrictedFields: restrictedFields ?? [],
            PermissionScopes: [],
            IsSystemProtectedAdmin: false
        );

    private (
        ImpersonateAdminCommandHandler Handler,
        IAdminPermissionCache PermissionCache
    ) BuildImpersonateHandler(ICurrentUser caller, Admin target, TokenGenerationModel tokenData)
    {
        var admins = Substitute.For<IAdminRepository>();
        admins.GetWithRolesAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);

        var security = Substitute.For<IAdminSecurityService>();
        security.ExtractTokenData(target).Returns(tokenData);

        var permissionCache = Substitute.For<IAdminPermissionCache>();

        var handler = new ImpersonateAdminCommandHandler(
            admins,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            _enc,
            Substitute.For<IAuditService>(),
            caller,
            security,
            permissionCache,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            _l
        );

        return (handler, permissionCache);
    }

    private (
        AssignRoleToAdminCommandHandler Handler,
        IIdentityUnitOfWork UnitOfWork
    ) BuildAssignRoleHandler(ICurrentUser caller, Admin target, Role role, Admin? callerWithRoles)
    {
        var admins = Substitute.For<IAdminRepository>();
        admins.GetByIdAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);
        admins.GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>()).Returns(callerWithRoles);

        var roles = Substitute.For<IRoleRepository>();
        roles.GetByIdAsync(role.Id, Arg.Any<CancellationToken>()).Returns(role);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new AssignRoleToAdminCommandHandler(
            admins,
            roles,
            Substitute.For<ITenantRepository>(),
            _enc,
            caller,
            Substitute.For<IDataScopeService>(),
            unitOfWork,
            Substitute.For<IRoleAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            _l
        );

        return (handler, unitOfWork);
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Security, multi-tenant isolation, least-privilege, and mock-purge tests covering Track 2
/// Principal Separation and Track 3 Colleagues, Governance Delegation, Break-Glass Policy,
/// Personal Access Tokens (PATs), and Plan/Support PIN guardrails.
/// </summary>
public sealed class PrincipalGovernanceAndPatSecurityTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly ISovereignAccountRepository _sovereignRepo =
        Substitute.For<ISovereignAccountRepository>();
    private readonly IPermissionRepository _permissionRepo =
        Substitute.For<IPermissionRepository>();
    private readonly ITenantPermissionRepository _tenantPermissionRepo =
        Substitute.For<ITenantPermissionRepository>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();

    private static Permission MakePerm(string code, bool platformOnly = false)
    {
        var parts = code.Split('.', 2);
        return new Permission
        {
            Id = Guid.NewGuid(),
            Resource = parts[0],
            Action = parts.Length > 1 ? parts[1] : "manage",
            NameEn = code,
            Category = parts[0],
            PlatformOnly = platformOnly,
            IsDeleted = false,
        };
    }

    private static global::Identity.Domain.Entities.User MakeUserWithPermissions(
        Guid userId,
        Guid? tenantId,
        string username,
        bool isSuperUser,
        params Permission[] permissions
    )
    {
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = isSuperUser ? "SUPER_USER" : "OPERATOR",
            NameEn = isSuperUser ? "Super User" : "Operator",
            IsSystem = isSuperUser,
            IsTenantSuperUser = isSuperUser && tenantId.HasValue,
        };
        foreach (var perm in permissions)
        {
            role.RolePermissions.Add(
                new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = perm.Id,
                    Permission = perm,
                }
            );
        }

        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = username,
            Email = $"{username}@scripe-dev.local",
            FirstName = username,
            LastName = "User",
            IsSuperUser = isSuperUser,
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = false,
            IsDeleted = false,
            Tenant = tenantId.HasValue
                ? new Tenant
                {
                    Id = tenantId.Value,
                    Name = "Tenant Org",
                    IsActive = true,
                }
                : null,
        };
        user.UserRoles.Add(
            new UserRole
            {
                UserId = userId,
                RoleId = role.Id,
                TenantId = tenantId,
                IsActive = true,
                Role = role,
            }
        );
        return user;
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    public async Task PrincipalContext_SeparatesSessionPrivilegeFromOwnerProtection(
        bool personalAccessToken,
        bool membership,
        bool expectedSuperUser
    )
    {
        var user = MakeUserWithPermissions(Guid.NewGuid(), null, "platform.root", true);
        user.IsProtected = true;
        _ctx.CurrentUser.Id.Returns(user.Id);
        _ctx.CurrentUser.IsPersonalAccessToken.Returns(personalAccessToken);
        _ctx.CurrentUser.IsMembershipContext.Returns(membership);
        _ctx.CurrentUser.IsSuperUser.Returns(true);
        _sovereignRepo.CountActivePlatformSuperUsersAsync(Arg.Any<CancellationToken>()).Returns(1);
        var resolver = new AccountPrincipalContextResolver(
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.CurrentUser
        );

        var context = await resolver.ResolveAsync(user, [], CancellationToken.None);

        Assert.Equal(expectedSuperUser, context.IsSuperUser);
        Assert.Equal(expectedSuperUser, context.HasStandingRootAuthority);
        Assert.True(context.IsSolePrimaryOwner);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task PrincipalContext_ProtectionAndHistoricalRoleDoNotGrantSuperUser(
        bool isProtected,
        bool historicalRole
    )
    {
        var user = MakeUserWithPermissions(Guid.NewGuid(), null, "platform.operator", historicalRole);
        user.IsSuperUser = false;
        user.IsProtected = isProtected;
        user.UserRoles.Single().IsActive = false;
        _ctx.CurrentUser.Id.Returns(user.Id);
        _ctx.CurrentUser.IsSuperUser.Returns(false);
        var resolver = new AccountPrincipalContextResolver(
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.CurrentUser
        );

        var context = await resolver.ResolveAsync(user, [], CancellationToken.None);

        Assert.False(context.IsSuperUser);
        Assert.False(context.HasStandingRootAuthority);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Deactivation_ScopedCallerCannotDeactivateProtectedPlatformOwner(
        bool personalAccessToken,
        bool membership
    )
    {
        var user = MakeUserWithPermissions(Guid.NewGuid(), null, "platform.owner", true);
        user.IsProtected = true;
        user.IsAvailableForOperations = true;
        _ctx.CurrentUser.Id.Returns(user.Id);
        _ctx.CurrentUser.IsPersonalAccessToken.Returns(personalAccessToken);
        _ctx.CurrentUser.IsMembershipContext.Returns(membership);
        _userRepo.GetWithRolesAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _sovereignRepo.CountActivePlatformSuperUsersAsync(Arg.Any<CancellationToken>()).Returns(2);
        var command = new DeactivateAccountCommandHandler(
            _ctx.CurrentUser,
            _userRepo,
            _sovereignRepo,
            Substitute.For<IRefreshTokenRepository>(),
            _ctx.UnitOfWork,
            _auditService,
            _ctx.IdEncryption,
            _ctx.Localizer
        );

        var result = await command.Handle(new DeactivateAccountCommand(user.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        Assert.True(user.IsAvailableForOperations);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Governance_UsesOnlySessionGrantsForScopedCallers(bool pat, bool membership)
    {
        var user = MakeUserWithPermissions(Guid.NewGuid(), Guid.NewGuid(), "tenant.owner", true);
        user.IsProtected = true;
        var target = membership ? Guid.NewGuid() : user.TenantId!.Value;
        _ctx.CurrentUser.Id.Returns(user.Id);
        _ctx.CurrentUser.IsPersonalAccessToken.Returns(pat);
        _ctx.CurrentUser.IsMembershipContext.Returns(membership);
        _ctx.CurrentUser.EffectiveTenantId.Returns(target);
        _ctx.CurrentUser.Permissions.Returns(new[] { "contacts.read" });
        _ctx.CurrentUser.Roles.Returns(new[] { "MEMBER" });
        _ctx.CurrentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["contacts"] = ["email"] }
        );
        _userRepo.GetWithRolesAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        var home = _ctx.Mapper.Map<UserResponse>(user);
        _ctx.Mapper.Map<UserResponse>(user).Returns(home with
        {
            Permissions = ["tenants.delete"],
            Roles = [new UserRoleResponse("home", "Owner", "Owner", "OWNER", null, null, false, null)],
        });
        var query = new GetAccountGovernanceQueryHandler(
            _ctx.CurrentUser,
            _userRepo,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Mapper,
            _ctx.Localizer
        );

        var result = await query.Handle(new GetAccountGovernanceQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsSuperUser);
        Assert.True(result.Value.IsProtected);
        Assert.Equal("contacts.read", Assert.Single(result.Value.EffectivePermissions).Code);
        if (pat)
            Assert.Empty(result.Value.AssignedRoles);
        else
            Assert.Equal("MEMBER", Assert.Single(result.Value.AssignedRoles).RoleCode);
        if (membership)
            Assert.Equal("email", Assert.Single(result.Value.RestrictedFields!["contacts"]));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    public async Task IntegrationScopes_RequireCurrentSessionAuthority(
        bool superUser,
        bool pat,
        bool membership,
        bool expectExtraScope
    )
    {
        var allowed = MakePerm("contacts.read");
        var extra = MakePerm("tenants.delete", platformOnly: true);
        var user = MakeUserWithPermissions(Guid.NewGuid(), null, "platform.user", superUser, allowed);
        user.IsProtected = true;
        _ctx.CurrentUser.Id.Returns(user.Id);
        _ctx.CurrentUser.IsPersonalAccessToken.Returns(pat);
        _ctx.CurrentUser.IsMembershipContext.Returns(membership);
        _ctx.CurrentUser.IsSystemProtectedUser.Returns(true);
        _ctx.CurrentUser.Permissions.Returns(new[] { allowed.PermissionCode });
        _userRepo.GetWithRolesAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _permissionRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([allowed, extra]);
        var query = new GetAccountIntegrationsQueryHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo
        );

        var result = await query.Handle(new GetAccountIntegrationsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectExtraScope, result.Value.ScopeCatalog!.Any(s => s.Code == extra.PermissionCode));
    }

    /// <summary>
    /// Verifies canonical PlatformUser vs TenantUser separation including sole owner checks.
    /// </summary>
    [Fact]
    public async Task PrincipalContextResolver_ShouldSeparatePlatformUserAndTenantUserAccurately()
    {
        var platId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var tenantUserId = Guid.NewGuid();

        var platUser = MakeUserWithPermissions(platId, null, "platform.root", isSuperUser: true);
        var tenantUser = MakeUserWithPermissions(
            tenantUserId,
            tenantId,
            "ahly.user",
            isSuperUser: true
        );
        tenantUser.Tenant = new Tenant { Id = tenantId, Name = "Al-Ahly Sporting Club" };

        _sovereignRepo
            .GetClubMembershipsAsync(platId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserClubMembershipReadModel>());
        _sovereignRepo.CountActivePlatformSuperUsersAsync(Arg.Any<CancellationToken>()).Returns(1);

        _sovereignRepo
            .GetClubMembershipsAsync(tenantUserId, Arg.Any<CancellationToken>())
            .Returns([
                new UserClubMembershipReadModel(
                    MembershipId: Guid.NewGuid(),
                    TenantId: tenantId,
                    TenantName: "Al-Ahly Sporting Club",
                    TenantSlug: "al-ahly",
                    EditionName: "Sports Enterprise",
                    RoleTitle: "Super User",
                    IsPrimary: true,
                    JoinedAtUtc: DateTime.UtcNow.AddMonths(-6)
                ),
            ]);
        _sovereignRepo
            .CountActiveTenantSuperUsersAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(2);

        var cairoBranchId = Guid.NewGuid();
        var alexBranchId = Guid.NewGuid();
        tenantUser.ActiveBranchName = "Cairo HQ";
        platUser.ActiveBranchName = "Forged Platform Branch";

        var branchReader = Substitute.For<IBranchOperationsReader>();
        branchReader
            .GetActiveByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new BranchOperationsSummary(cairoBranchId, tenantId, "Cairo HQ", "Africa/Cairo"),
                new BranchOperationsSummary(
                    alexBranchId,
                    tenantId,
                    "Alexandria Annex",
                    "Africa/Cairo"
                ),
            ]);
        var scopeAccessResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeAccessResolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([cairoBranchId]));

        _ctx.CurrentUser.IsSuperUser.Returns(true);
        var resolver = new AccountPrincipalContextResolver(
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.CurrentUser,
            branchReader,
            scopeAccessResolver
        );

        var platCtx = await resolver.ResolveAsync(platUser, CancellationToken.None);
        Assert.Equal("PlatformUser", platCtx.PrincipalKind);
        Assert.True(platCtx.IsSuperUser);
        Assert.True(platCtx.HasStandingRootAuthority);
        Assert.True(platCtx.IsSolePrimaryOwner);
        Assert.Equal("Platform Sovereign", platCtx.ControlPlaneLabel);
        Assert.Null(platCtx.ActiveTenantId);
        Assert.Null(platCtx.ActiveBranchId);
        Assert.Null(platCtx.ActiveBranchName);
        Assert.Empty(platCtx.AvailableBranches);

        var tenantCtx = await resolver.ResolveAsync(tenantUser, CancellationToken.None);
        Assert.Equal("TenantUser", tenantCtx.PrincipalKind);
        Assert.True(tenantCtx.IsSuperUser);
        Assert.False(tenantCtx.HasStandingRootAuthority);
        Assert.False(tenantCtx.IsSolePrimaryOwner);
        Assert.Equal("Al-Ahly Sporting Club", tenantCtx.ControlPlaneLabel);
        Assert.Equal("Al-Ahly Sporting Club", tenantCtx.ActiveTenantName);
        var onlyBranch = Assert.Single(tenantCtx.AvailableBranches);
        Assert.Equal("Cairo HQ", onlyBranch.BranchName);
        Assert.Equal(_ctx.IdEncryption.Encrypt(cairoBranchId), onlyBranch.BranchId);
        Assert.True(onlyBranch.IsCurrent);
        Assert.Equal(onlyBranch.BranchId, tenantCtx.ActiveBranchId);
        Assert.Equal("Cairo HQ", tenantCtx.ActiveBranchName);
    }

    /// <summary>
    /// Verifies colleague search enforces strict tenant isolation (zero cross-tenant leakage).
    /// </summary>
    [Fact]
    public async Task GetAccountColleagues_ShouldEnforceStrictTenantIsolation()
    {
        var callerId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var caller = MakeUserWithPermissions(callerId, tenantA, "caller.ahly", false);
        var sameTenantColleague = MakeUserWithPermissions(
            Guid.NewGuid(),
            tenantA,
            "coach.ahly",
            false
        );
        sameTenantColleague.IsProtected = true;
        var otherTenantUser = MakeUserWithPermissions(
            Guid.NewGuid(),
            tenantB,
            "rival.city",
            false
        );

        _ctx.CurrentUser.Id.Returns(callerId);
        _ctx.CurrentUser.IsOperationalUser.Returns(true);
        _ctx.CurrentUser.TenantId.Returns(tenantA);
        _userRepo.GetWithRolesAsync(callerId, Arg.Any<CancellationToken>()).Returns(caller);
        _sovereignRepo
            .SearchColleaguesAsync(tenantA, false, callerId, "a", 25, Arg.Any<CancellationToken>())
            .Returns([sameTenantColleague]);

        var handler = new GetAccountColleaguesQueryHandler(
            _ctx.CurrentUser,
            _userRepo,
            _sovereignRepo,
            _ctx.IdEncryption
        );

        var result = await handler.Handle(
            new GetAccountColleaguesQuery("a", 25),
            CancellationToken.None
        );
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("coach.ahly", result.Value[0].Username);
        Assert.False(result.Value[0].IsSuperUser);
        Assert.DoesNotContain(result.Value, c => c.Username == otherTenantUser.Username);
    }

    /// <summary>
    /// Verifies colleague delegation blocks self-delegation, cross-tenant targets, and privilege
    /// escalation beyond caller effective permissions, while succeeding for authorized colleague scopes.
    /// </summary>
    [Fact]
    public async Task CreateGovernanceDelegation_ShouldBlockSelfCrossTenantAndPrivilegeEscalation()
    {
        var callerId = Guid.NewGuid();
        var colleagueId = Guid.NewGuid();
        var outsiderId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var permView = MakePerm("crm.leads.view");
        var permDeleteAll = MakePerm("billing.refund.approve");

        var caller = MakeUserWithPermissions(callerId, tenantA, "lead.manager", false, permView);
        var colleague = MakeUserWithPermissions(
            colleagueId,
            tenantA,
            "colleague.a",
            false,
            permView
        );
        var outsider = MakeUserWithPermissions(outsiderId, tenantB, "outsider.b", false);

        _ctx.CurrentUser.Id.Returns(callerId);
        _ctx.CurrentUser.TenantId.Returns(tenantA);
        _userRepo.GetWithRolesAsync(callerId, Arg.Any<CancellationToken>()).Returns(caller);
        _userRepo.GetByIdAsync(colleagueId, Arg.Any<CancellationToken>()).Returns(colleague);
        _userRepo.GetByIdAsync(outsiderId, Arg.Any<CancellationToken>()).Returns(outsider);
        _sovereignRepo
            .ResolveDelegationTargetAsync(
                tenantA,
                false,
                callerId,
                colleagueId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(colleague);
        _sovereignRepo
            .ResolveDelegationTargetAsync(
                tenantA,
                false,
                callerId,
                outsiderId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((global::Identity.Domain.Entities.User?)null);
        _permissionRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([permView, permDeleteAll]);
        _permissionRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new List<string>());
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns([permView.Id, permDeleteAll.Id]);

        var handler = new CreateAccountGovernanceActionCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo,
            _ctx.NotificationService
        );

        var starts = DateTime.UtcNow.AddMinutes(5);
        var ends = starts.AddDays(3);

        // 1. Self-delegation MUST fail.
        var selfResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["crm.leads.view"],
                    starts,
                    ends,
                    "Self test",
                    TargetUserId: _ctx.IdEncryption.Encrypt(callerId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(selfResult.IsFailure);

        // 2. Cross-tenant target MUST fail.
        var crossTenantResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["crm.leads.view"],
                    starts,
                    ends,
                    "Cross-tenant test",
                    TargetUserId: _ctx.IdEncryption.Encrypt(outsiderId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(crossTenantResult.IsFailure);
        Assert.Equal("Identity.ColleagueNotFound", crossTenantResult.Error.Code);

        // 3. Privilege escalation beyond caller's own permissions MUST fail.
        var escalationResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["billing.refund.approve"],
                    starts,
                    ends,
                    "Unheld permission",
                    TargetUserId: _ctx.IdEncryption.Encrypt(colleagueId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(escalationResult.IsFailure);
        Assert.Equal("Identity.InsufficientPermissions", escalationResult.Error.Code);

        // 4. Valid same-tenant colleague delegation within caller permissions MUST succeed.
        var validResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["crm.leads.view"],
                    starts,
                    ends,
                    "Annual leave coverage",
                    TargetUserId: _ctx.IdEncryption.Encrypt(colleagueId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(validResult.IsSuccess);
        await _sovereignRepo
            .Received(1)
            .AddDelegationAsync(
                Arg.Is<UserDelegation>(d =>
                    d.PrincipalUserId == callerId
                    && d.DelegateUserId == colleagueId
                    && d.DelegationType != "BreakGlass"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies Break-Glass enforces strict server-side eligibility, rejects PlatformUsers,
    /// rejects unseeded/unlicensed tenant scopes (fail-closed when <c>GetPermissionIdsForTenantAsync</c> is empty),
    /// blocks TTL > 4h, and emits high-severity <see cref="NotificationType.Error"/> alerts when granted.
    /// </summary>
    [Fact]
    public async Task CreateBreakGlass_ShouldValidatePolicyCeilingFailClosedOnEmptyTenantPerms_AndEmitErrorAlert()
    {
        var tenantId = Guid.NewGuid();
        var platUserId = Guid.NewGuid();
        var standardUserId = Guid.NewGuid();
        var tenantSuperId = Guid.NewGuid();

        var permView = MakePerm("venue.bookings.view");
        var permManage = MakePerm("venue.bookings.manage");
        var permPlatformOnly = MakePerm("tenants.manage", platformOnly: true);

        var platUser = MakeUserWithPermissions(
            platUserId,
            null,
            "plat.su",
            true,
            permPlatformOnly
        );
        var standardUser = MakeUserWithPermissions(
            standardUserId,
            tenantId,
            "regular.staff",
            false,
            permView
        );
        var tenantSuper = MakeUserWithPermissions(
            tenantSuperId,
            tenantId,
            "club.super",
            true,
            permView
        );

        _userRepo.GetWithRolesAsync(platUserId, Arg.Any<CancellationToken>()).Returns(platUser);
        _userRepo
            .GetWithRolesAsync(standardUserId, Arg.Any<CancellationToken>())
            .Returns(standardUser);
        _userRepo
            .GetWithRolesAsync(tenantSuperId, Arg.Any<CancellationToken>())
            .Returns(tenantSuper);
        _permissionRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([permView, permManage, permPlatformOnly]);
        _permissionRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns(["tenants.manage"]);

        var handler = new CreateAccountGovernanceActionCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo,
            _ctx.NotificationService
        );

        var starts = DateTime.UtcNow;

        // 1. PlatformUser excluded from Break-Glass (already has standing authority).
        _ctx.CurrentUser.Id.Returns(platUserId);
        _ctx.CurrentUser.TenantId.Returns((Guid?)null);
        var platBreakGlass = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["tenants.manage"],
                    starts,
                    starts.AddHours(1),
                    "Incident response",
                    IncidentTicketId: "INC-9001"
                )
            ),
            CancellationToken.None
        );
        Assert.True(platBreakGlass.IsFailure);
        Assert.Equal("Identity.BreakGlassNotApplicable", platBreakGlass.Error.Code);

        // 2. Non-eligible regular staff cannot self-elevate merely by supplying a ticket string.
        _ctx.CurrentUser.Id.Returns(standardUserId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([permView.Id, permManage.Id]);
        var staffAttempt = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["venue.bookings.manage"],
                    starts,
                    starts.AddHours(1),
                    "Trying ticket bypass",
                    IncidentTicketId: "INC-1001"
                )
            ),
            CancellationToken.None
        );
        Assert.True(staffAttempt.IsFailure);
        Assert.Equal("Identity.BreakGlassIneligible", staffAttempt.Error.Code);

        // 3. Fail-closed when Tenant has 0 seeded TenantPermissions (regression check for #12/#14 item 4).
        _ctx.CurrentUser.Id.Returns(tenantSuperId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        var unseededAttempt = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["venue.bookings.manage"],
                    starts,
                    starts.AddHours(1),
                    "Unlicensed module probe",
                    IncidentTicketId: "INC-2001"
                )
            ),
            CancellationToken.None
        );
        Assert.True(unseededAttempt.IsFailure);
        Assert.Equal("Identity.BreakGlassScopeExceeded", unseededAttempt.Error.Code);

        // 4. Tenant SuperUser with seeded TenantPermission pool succeeds for <= 4h & tenant-licensed scope,
        //    rejects PlatformOnly scope & >4h TTL, and sends NotificationType.Error alert.
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([permView.Id, permManage.Id]);

        var ttlExceeded = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["venue.bookings.manage"],
                    starts,
                    starts.AddHours(5),
                    "Overlong window",
                    IncidentTicketId: "INC-3001"
                )
            ),
            CancellationToken.None
        );
        Assert.True(ttlExceeded.IsFailure);

        var platformScopeAttempt = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["tenants.manage"],
                    starts,
                    starts.AddHours(2),
                    "Scope escape attempt",
                    IncidentTicketId: "INC-3002"
                )
            ),
            CancellationToken.None
        );
        Assert.True(platformScopeAttempt.IsFailure);
        Assert.Equal("Identity.PlatformScopeDenied", platformScopeAttempt.Error.Code);

        var validBreakGlass = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["venue.bookings.manage"],
                    starts,
                    starts.AddHours(2),
                    "Emergency matchday gate recovery",
                    IncidentTicketId: "INC-4001"
                )
            ),
            CancellationToken.None
        );
        Assert.True(validBreakGlass.IsSuccess);
        await _ctx
            .NotificationService.Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Break-Glass", StringComparison.OrdinalIgnoreCase)),
                Arg.Any<string>(),
                NotificationType.Error,
                Arg.Any<NotificationTarget>(),
                tenantSuperId,
                tenantId,
                NotificationCategory.Security,
                "/account/governance",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies PAT scope catalog excludes <c>PlatformOnly</c> permissions for tenants, enforces least privilege,
    /// rolls/rotates hash securely while enforcing ownership, and returns zero fabricated SSO providers or telemetry rates.
    /// </summary>
    [Fact]
    public async Task IntegrationsAndPats_ShouldEnforceLeastPrivilegePurgeMockIdpsAndRollTokensSafely()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();

        var permView = MakePerm("crm.leads.view");
        var permOperationalUserOnly = MakePerm("system.keys.rotate", platformOnly: true);
        var owner = MakeUserWithPermissions(ownerId, tenantId, "pat.owner", false, permView);

        _ctx.CurrentUser.Id.Returns(ownerId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _userRepo.GetWithRolesAsync(ownerId, Arg.Any<CancellationToken>()).Returns(owner);
        _permissionRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns([permView, permOperationalUserOnly]);
        _permissionRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns(["system.keys.rotate"]);
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([permView.Id]);

        var existingPat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            UserId = ownerId,
            TenantId = tenantId,
            Name = "CI Exporter",
            TokenPrefix = "scr_pat_old",
            TokenHash = "old_hash",
            ScopesJson = "[\"crm.leads.view\"]",
            AllowedCidrsJson = "[\"10.10.0.0/16\"]",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _sovereignRepo
            .GetPersonalAccessTokensAsync(ownerId, Arg.Any<CancellationToken>())
            .Returns([existingPat]);
        _sovereignRepo
            .GetIdentityProvidersWithLinksAsync(ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserIdentityProviderLinkReadModel>());

        // 1. Integrations query returns empty SSO providers (NO Entra/Okta/Google fabrication) & honest null rates.
        var intQueryHandler = new GetAccountIntegrationsQueryHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo
        );

        var intResult = await intQueryHandler.Handle(
            new GetAccountIntegrationsQuery(),
            CancellationToken.None
        );
        Assert.True(intResult.IsSuccess);
        Assert.Equal("TenantUser", intResult.Value.PrincipalKind);
        Assert.Empty(intResult.Value.ConnectedSsoProviders);
        Assert.NotNull(intResult.Value.ScopeCatalog);
        Assert.DoesNotContain(intResult.Value.ScopeCatalog!, s => s.Code == "system.keys.rotate");
        Assert.Single(intResult.Value.PersonalAccessTokens);
        Assert.Null(intResult.Value.PersonalAccessTokens[0].RateLimitPerMinute);
        Assert.Null(intResult.Value.PersonalAccessTokens[0].DailyRequestCount);

        // 2. PAT Creation blocks PlatformOnly / unheld scopes and validates CIDRs.
        var createHandler = new CreateAccountIntegrationItemCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _ctx.NotificationService,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo
        );

        var platformScopePat = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest(
                    "PAT",
                    "Rogue Token",
                    ["system.keys.rotate"],
                    14
                )
            ),
            CancellationToken.None
        );
        Assert.True(platformScopePat.IsFailure);
        Assert.Equal("Identity.PlatformScopeDenied", platformScopePat.Error.Code);

        var invalidCidrPat = await createHandler.Handle(
            new CreateAccountIntegrationItemCommand(
                new CreateAccountIntegrationItemRequest(
                    "PAT",
                    "Bad CIDR",
                    ["crm.leads.view"],
                    14,
                    AllowedCidrs: ["not-a-cidr"]
                )
            ),
            CancellationToken.None
        );
        Assert.True(invalidCidrPat.IsFailure);

        // 3. PAT Roll rotates secret hash cleanly and enforces cross-owner denial.
        _sovereignRepo
            .GetPersonalAccessTokenByIdAsync(existingPat.Id, Arg.Any<CancellationToken>())
            .Returns(existingPat);

        var rollHandler = new RollPersonalAccessTokenCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _ctx.NotificationService
        );

        _ctx.CurrentUser.Id.Returns(attackerId);
        var crossOwnerRoll = await rollHandler.Handle(
            new RollPersonalAccessTokenCommand(_ctx.IdEncryption.Encrypt(existingPat.Id)),
            CancellationToken.None
        );
        Assert.True(crossOwnerRoll.IsFailure);

        _ctx.CurrentUser.Id.Returns(ownerId);
        var rollResult = await rollHandler.Handle(
            new RollPersonalAccessTokenCommand(_ctx.IdEncryption.Encrypt(existingPat.Id)),
            CancellationToken.None
        );
        Assert.True(rollResult.IsSuccess);
        Assert.StartsWith(
            "scr_pat_",
            rollResult.Value.OneTimePlaintextSecret!,
            StringComparison.Ordinal
        );
        Assert.NotEqual("old_hash", existingPat.TokenHash);

        // 4. Expired PAT cannot be rolled without re-issuance / quota admission.
        var expiredPat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            UserId = ownerId,
            TenantId = tenantId,
            Name = "Expired PAT",
            TokenPrefix = "scr_pat_expir...",
            TokenHash = "expired_hash",
            ScopesJson = "[\"crm.leads.view\"]",
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1),
        };
        _sovereignRepo
            .GetPersonalAccessTokenByIdAsync(expiredPat.Id, Arg.Any<CancellationToken>())
            .Returns(expiredPat);
        _ctx.UnitOfWork.ClearReceivedCalls();

        var expiredRoll = await rollHandler.Handle(
            new RollPersonalAccessTokenCommand(_ctx.IdEncryption.Encrypt(expiredPat.Id)),
            CancellationToken.None
        );
        Assert.True(expiredRoll.IsFailure);
        Assert.Equal(ErrorType.Validation, expiredRoll.Error.Type);
        Assert.Equal("expired_hash", expiredPat.TokenHash);
        await _ctx.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies PlatformUser guardrails on commercial SaaS Plan & Support Verification PIN actions.
    /// </summary>
    [Fact]
    public async Task AccountPlanAndActions_ShouldFailClosedForPlatformUsers()
    {
        var platId = Guid.NewGuid();
        var platUser = MakeUserWithPermissions(platId, null, "platform.chief", true);

        _ctx.CurrentUser.Id.Returns(platId);
        _ctx.CurrentUser.TenantId.Returns((Guid?)null);
        _ctx.CurrentUser.IsSuperUser.Returns(true);
        _userRepo.GetWithRolesAsync(platId, Arg.Any<CancellationToken>()).Returns(platUser);
        _sovereignRepo
            .GetClubMembershipsAsync(platId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserClubMembershipReadModel>());
        _sovereignRepo.CountActivePlatformSuperUsersAsync(Arg.Any<CancellationToken>()).Returns(2);
        _sovereignRepo
            .GetResourceUsageCountsAsync(platId, null, Arg.Any<CancellationToken>())
            .Returns(new TenantResourceUsageCounts(2, 3, 0, 1));

        var resolver = new AccountPrincipalContextResolver(
            _sovereignRepo,
            _ctx.IdEncryption,
            _ctx.CurrentUser
        );
        var planHandler = new GetAccountPlanQueryHandler(
            _ctx.CurrentUser,
            _userRepo,
            _sovereignRepo,
            _ctx.Mapper,
            _ctx.Localizer,
            principalResolver: resolver
        );

        var planResult = await planHandler.Handle(
            new GetAccountPlanQuery(),
            CancellationToken.None
        );
        Assert.True(planResult.IsSuccess);
        Assert.True(planResult.Value.IsPlatformSovereign);
        Assert.Null(planResult.Value.SupportVerificationPin);
        Assert.Equal("PlatformUser", planResult.Value.PrincipalContext?.PrincipalKind);

        var planActionHandler = new CreateAccountPlanActionCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _auditService,
            Substitute.For<ISender>(),
            _ctx.Localizer
        );
        var rotatePinAttempt = await planActionHandler.Handle(
            new CreateAccountPlanActionCommand(
                new CreateAccountPlanActionRequest("RotateSupportPin")
            ),
            CancellationToken.None
        );
        Assert.True(rotatePinAttempt.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, rotatePinAttempt.Error.Code);
    }

    /// <summary>
    /// Verifies Identity.VacationDelegation enforces edition feature gating on colleague delegation
    /// for TenantUsers while allowing PlatformUsers and leaving emergency Break-Glass unaffected.
    /// </summary>
    [Fact]
    public async Task CreateGovernanceDelegation_ShouldEnforceVacationDelegationFeatureGate()
    {
        var callerId = Guid.NewGuid();
        var colleagueId = Guid.NewGuid();
        var platUserId = Guid.NewGuid();
        var platColleagueId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var permView = MakePerm("crm.leads.view");
        var permPlat = MakePerm("platform.tenants.view", platformOnly: true);

        var tenantCaller = MakeUserWithPermissions(
            callerId,
            tenantId,
            "lead.manager",
            false,
            permView
        );
        var tenantColleague = MakeUserWithPermissions(
            colleagueId,
            tenantId,
            "colleague.a",
            false,
            permView
        );
        var platCaller = MakeUserWithPermissions(platUserId, null, "plat.chief", true, permPlat);
        var platColleague = MakeUserWithPermissions(
            platColleagueId,
            null,
            "plat.ops",
            true,
            permPlat
        );

        _userRepo.GetWithRolesAsync(callerId, Arg.Any<CancellationToken>()).Returns(tenantCaller);
        _userRepo.GetWithRolesAsync(platUserId, Arg.Any<CancellationToken>()).Returns(platCaller);
        _sovereignRepo
            .ResolveDelegationTargetAsync(
                tenantId,
                false,
                callerId,
                colleagueId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(tenantColleague);
        _sovereignRepo
            .ResolveDelegationTargetAsync(
                null,
                true,
                platUserId,
                platColleagueId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(platColleague);
        _permissionRepo
            .GetFilteredAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([permView, permPlat]);
        _tenantPermissionRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([permView.Id]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Identity.VacationDelegation", Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new CreateAccountGovernanceActionCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo,
            _ctx.NotificationService,
            featureChecker
        );

        var starts = DateTime.UtcNow.AddMinutes(5);
        var ends = starts.AddDays(3);

        // 1. TenantUser fails closed when Identity.VacationDelegation is disabled.
        _ctx.CurrentUser.Id.Returns(callerId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var blockedResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["crm.leads.view"],
                    starts,
                    ends,
                    "Planned PTO",
                    _ctx.IdEncryption.Encrypt(colleagueId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(blockedResult.IsFailure);
        Assert.Equal("Entitlements.FeatureDisabled", blockedResult.Error.Code);
        Assert.Equal(ErrorType.Forbidden, blockedResult.Error.Type);
        await _sovereignRepo
            .DidNotReceive()
            .AddDelegationAsync(Arg.Any<UserDelegation>(), Arg.Any<CancellationToken>());

        // 2. Break-Glass is NOT gated by Identity.VacationDelegation.
        var breakGlassAttempt = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["crm.leads.view"],
                    starts,
                    starts.AddHours(2),
                    "Incident recovery",
                    null,
                    "INC-9001"
                )
            ),
            CancellationToken.None
        );
        Assert.NotEqual("Entitlements.FeatureDisabled", breakGlassAttempt.Error.Code);

        // 3. TenantUser succeeds once Identity.VacationDelegation is enabled.
        featureChecker
            .IsEnabledAsync(tenantId, "Identity.VacationDelegation", Arg.Any<CancellationToken>())
            .Returns(true);
        var allowedResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["crm.leads.view"],
                    starts,
                    ends,
                    "Planned PTO",
                    _ctx.IdEncryption.Encrypt(colleagueId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(allowedResult.IsSuccess);

        // 4. PlatformUser bypasses tenant edition gate cleanly.
        featureChecker.ClearReceivedCalls();
        _ctx.CurrentUser.Id.Returns(platUserId);
        _ctx.CurrentUser.TenantId.Returns((Guid?)null);
        var platResult = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "DelegateAuthority",
                    null,
                    ["platform.tenants.view"],
                    starts,
                    ends,
                    "Cross-shift handover",
                    _ctx.IdEncryption.Encrypt(platColleagueId)
                )
            ),
            CancellationToken.None
        );
        Assert.True(platResult.IsSuccess);
        await featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("BreakGlass")]
    [InlineData("DelegateAuthority")]
    public async Task CreateAccountGovernanceAction_RejectsPersonalAccessTokenCaller(
        string actionType
    )
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.CurrentUser.IsPersonalAccessToken.Returns(true);

        var handler = new CreateAccountGovernanceActionCommandHandler(
            _ctx.CurrentUser,
            _sovereignRepo,
            _ctx.UnitOfWork,
            _ctx.IdEncryption,
            _auditService,
            _ctx.Localizer,
            _userRepo,
            _permissionRepo,
            _tenantPermissionRepo,
            _ctx.NotificationService
        );

        var res = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    actionType,
                    null,
                    ["crm.leads.view"],
                    DateTime.UtcNow,
                    DateTime.UtcNow.AddHours(2),
                    "PAT attempt"
                )
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal(ErrorType.Forbidden, res.Error.Type);
        Assert.Equal(ErrorCodes.Forbidden, res.Error.Code);
        await _userRepo
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _sovereignRepo
            .DidNotReceive()
            .AddDelegationAsync(Arg.Any<UserDelegation>(), Arg.Any<CancellationToken>());
    }
}

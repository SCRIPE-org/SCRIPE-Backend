using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Queries.User;

/// <summary>
/// Unit tests verifying tenant-context parity and cross-tenant boundaries for
/// <see cref="GetCurrentPrincipalQueryHandler"/> across home, drill-down, and membership modes.
/// </summary>
public sealed class GetCurrentPrincipalQueryHandlerTests : IDisposable
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly IUserSecurityService _userSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
    private readonly GetCurrentPrincipalQueryHandler _handler;

    public GetCurrentPrincipalQueryHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new GetCurrentPrincipalQueryHandler(
            _userRepository,
            _currentUser,
            _mapper,
            _localizer,
            _cache,
            _userSecurityService,
            _permissionCache
        );
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task Handle_TenantUserDrillingDownIntoChildTenant_SucceedsUsingHomeClaimTenantId()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(childTenantId);
        _currentUser.TenantId.Returns(childTenantId);
        _currentUser.IsMembershipContext.Returns(false);

        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: true);
        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_USER"],
                    ["users.view", "tenants.drill_down"],
                    homeTenantId,
                    $"/{homeTenantId}/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<UserResponse>(user)
            .Returns(CreateMappedResponse(userId, homeTenantId, isSuperUser: true));

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsSuperUser.Should().BeTrue();
        result.Value.Permissions.Should().Equal(["users.view", "tenants.drill_down"]);
    }

    [Fact]
    public async Task Handle_CrossTenantForgedClaimTenantId_ReturnsUnauthorized()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(foreignTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(foreignTenantId);

        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);
        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_TenantClaimTargetingPlatformUser_ReturnsUnauthorized()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(tenantId);

        var platformUser = CreateActiveUser(userId, tenantId: null, isSuperUser: true);
        _userRepository
            .GetWithRolesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(platformUser);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_IsolatesCacheAndScopesPermissionsAndSuperUser()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var partnerTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(partnerTenantId);
        _currentUser.TenantId.Returns(partnerTenantId);
        _currentUser.IsMembershipContext.Returns(true);
        _currentUser.Permissions.Returns(["crm.leads.view"]);
        _currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: true);
        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_USER"],
                    ["users.view", "roles.manage"],
                    homeTenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<UserResponse>(user)
            .Returns(CreateMappedResponse(userId, homeTenantId, isSuperUser: true));

        var membershipResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        membershipResult.IsSuccess.Should().BeTrue();
        membershipResult.Value.IsSuperUser.Should().BeFalse();
        membershipResult.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // Switching to drill-down on the same target tenant ID must not hit the membership cache entry.
        _currentUser.IsMembershipContext.Returns(false);
        var drillDownResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        drillDownResult.IsSuccess.Should().BeTrue();
        drillDownResult.Value.IsSuperUser.Should().BeTrue();
        drillDownResult.Value.Permissions.Should().Equal(["users.view", "roles.manage"]);
    }

    [Fact]
    public async Task Handle_PatCaller_IsolatesPermissionsAndCacheAndDoesNotPrimeHomeCache()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: true);

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var homeProfile = CreateMappedResponse(userId, homeTenantId, isSuperUser: true) with
        {
            Roles =
            [
                new UserRoleResponse(
                    RoleId: "home-role",
                    RoleNameEn: "Tenant owner",
                    RoleNameAr: "مالك المستأجر",
                    RoleCode: "TENANT_SUPER_USER",
                    TenantId: homeTenantId.ToString("N"),
                    TenantName: "Home Club",
                    InheritToChildren: true,
                    ExpiresAt: null,
                    IsTenantSuperUser: true
                ),
            ],
        };
        _mapper.Map<UserResponse>(user).Returns(homeProfile);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPER_USER"],
                    Permissions: ["users.manage", "crm.leads.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    )
                    {
                        ["crm.leads"] = ["ssn"],
                    },
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    IsSystemProtectedUser: false
                )
            );

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(true);
        _currentUser.Permissions.Returns(new[] { "crm.leads.view" });

        var firstPatResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        firstPatResult.IsSuccess.Should().BeTrue();
        firstPatResult.Value.IsSuperUser.Should().BeFalse();
        firstPatResult.Value.Roles.Should().BeEmpty();
        firstPatResult.Value.Permissions.Should().Equal(["crm.leads.view"]);
        firstPatResult.Value.RestrictedFields.Should().ContainKey("crm.leads");
        _permissionCache
            .DidNotReceive()
            .PrimeCache(
                Arg.Any<Guid>(),
                Arg.Any<List<string>>(),
                Arg.Any<List<string>>(),
                Arg.Any<Dictionary<string, List<string>>>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<bool>()
            );

        // Second PAT with broader scope must NOT reuse the narrow PAT cached principal.
        _currentUser.Permissions.Returns(new[] { "users.manage" });
        var secondPatResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        secondPatResult.IsSuccess.Should().BeTrue();
        secondPatResult.Value.Permissions.Should().Equal(["users.manage"]);
        secondPatResult.Value.Roles.Should().BeEmpty();

        // A subsequent home session still receives its own role metadata.
        _currentUser.IsPersonalAccessToken.Returns(false);
        var homeResult = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        homeResult.IsSuccess.Should().BeTrue();
        homeResult.Value.Roles.Should().Equal([homeProfile.Roles[0]]);
    }

    [Fact]
    public async Task Handle_WhenTokenDataRestrictedFieldsEmpty_DoesNotFallBackToStaleValues()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["users"] = ["staleClaimField"],
            }
        );

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        var mappedWithStale = CreateMappedResponse(userId, homeTenantId, isSuperUser: false) with
        {
            RestrictedFields = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase
            )
            {
                ["users"] = ["staleMappedField"],
            },
        };
        _mapper.Map<UserResponse>(user).Returns(mappedWithStale);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["CRM_MANAGER"],
                    Permissions: ["users.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    IsSystemProtectedUser: false
                )
            );

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RestrictedFields.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_PrincipalResponseCacheHelperInvalidation_ForcesFreshReload()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _mapper
            .Map<UserResponse>(user)
            .Returns(CreateMappedResponse(userId, homeTenantId, isSuperUser: false));
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["VIEWER"],
                    Permissions: ["users.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                ),
                new TokenGenerationModel(
                    Roles: ["EDITOR"],
                    Permissions: ["users.view", "users.update"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );

        var first = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.Permissions.Should().Equal(["users.view"]);

        // Without invalidation, cache returns stale first snapshot.
        var cached = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        cached.IsSuccess.Should().BeTrue();
        cached.Value.Permissions.Should().Equal(["users.view"]);

        Identity.Application.Services.PrincipalResponseCacheHelper.InvalidateUser(_cache, userId);

        var reloaded = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        reloaded.IsSuccess.Should().BeTrue();
        reloaded.Value.Permissions.Should().Equal(["users.view", "users.update"]);

        Identity.Application.Services.PrincipalResponseCacheHelper.InvalidateAll(_cache);
        await _userRepository.Received(2).GetWithRolesAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_ReplacesHomeRolesWithSwitchedMembershipRoles()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);

        var mappedWithHomeRoles = CreateMappedResponse(
            userId,
            homeTenantId,
            isSuperUser: false
        ) with
        {
            Roles =
            [
                new UserRoleResponse(
                    RoleId: Guid.NewGuid().ToString("N"),
                    RoleNameEn: "Home Super User",
                    RoleNameAr: "مدير",
                    RoleCode: "HOME_SUPER_USER",
                    TenantId: homeTenantId.ToString("N"),
                    TenantName: "Home Club",
                    InheritToChildren: false,
                    ExpiresAt: null
                ),
            ],
        };

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _mapper.Map<UserResponse>(user).Returns(mappedWithHomeRoles);
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["HOME_SUPER_USER"],
                    Permissions: ["users.manage"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(targetTenantId);
        _currentUser.TenantId.Returns(targetTenantId);
        _currentUser.IsMembershipContext.Returns(true);
        _currentUser.IsPersonalAccessToken.Returns(false);
        _currentUser.Roles.Returns(["CRM_REP"]);
        _currentUser.Permissions.Returns(["crm.leads.view"]);
        _currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsSuperUser.Should().BeFalse();
        result.Value.Roles.Select(r => r.RoleCode).Should().Equal(["CRM_REP"]);
        result.Value.Roles.Select(r => r.RoleCode).Should().NotContain("HOME_SUPER_USER");
        result.Value.Roles.Single().Priority.Should().Be(999);
    }

    [Fact]
    public async Task Handle_WhenRealUserPermissionCacheInvalidatesUserOrByRole_EvictsVersionedPrincipalCacheEndToEnd()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);

        using var sharedMemoryCache = new MemoryCache(new MemoryCacheOptions());
        var realPermissionCache = new UserPermissionCache(
            sharedMemoryCache,
            Substitute.For<IServiceProvider>(),
            NullLogger<UserPermissionCache>.Instance
        );
        var handler = new GetCurrentPrincipalQueryHandler(
            _userRepository,
            _currentUser,
            _mapper,
            _localizer,
            sharedMemoryCache,
            _userSecurityService,
            realPermissionCache
        );

        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _mapper
            .Map<UserResponse>(user)
            .Returns(CreateMappedResponse(userId, homeTenantId, isSuperUser: false));
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["CRM_REP"],
                    Permissions: ["crm.leads.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                ),
                new TokenGenerationModel(
                    Roles: ["CRM_MANAGER"],
                    Permissions: ["crm.leads.view", "crm.opportunities.approve"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>
                    {
                        ["crm.opportunities"] = ["margin"],
                    },
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                ),
                new TokenGenerationModel(
                    Roles: ["AUDITOR"],
                    Permissions: ["audit.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedUser: false
                )
            );

        var initial = await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        initial.IsSuccess.Should().BeTrue();
        initial.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // Still cached before invalidation.
        var stillCached = await handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        stillCached.IsSuccess.Should().BeTrue();
        stillCached.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // User-specific invalidation bumps user stamp inside the same shared MemoryCache.
        realPermissionCache.InvalidateUser(userId);
        var afterUserInvalidate = await handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        afterUserInvalidate.IsSuccess.Should().BeTrue();
        afterUserInvalidate
            .Value.Permissions.Should()
            .Equal(["crm.leads.view", "crm.opportunities.approve"]);
        afterUserInvalidate.Value.RestrictedFields.Should().ContainKey("crm.opportunities");

        // Role-wide invalidation bumps global stamp and evicts every user principal entry.
        realPermissionCache.InvalidateByRole(Guid.NewGuid());
        var afterRoleInvalidate = await handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        afterRoleInvalidate.IsSuccess.Should().BeTrue();
        afterRoleInvalidate.Value.Permissions.Should().Equal(["audit.view"]);
        afterRoleInvalidate.Value.RestrictedFields.Should().BeEmpty();
        await _userRepository.Received(3).GetWithRolesAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_InvalidatesOnRestrictedFieldsRolesOrPermissionsChange_AndHitsOnReorderedEquivalentInputs()
    {
        var userId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var partnerTenantId = Guid.NewGuid();
        var user = CreateActiveUser(userId, homeTenantId, isSuperUser: false);

        _userRepository.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _mapper
            .Map<UserResponse>(user)
            .Returns(CreateMappedResponse(userId, homeTenantId, isSuperUser: false));
        _userSecurityService
            .ExtractTokenData(user)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["HOME_VIEWER"],
                    Permissions: ["users.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    IsSystemProtectedUser: false
                )
            );

        // Keep user, tenant, hierarchy, impersonation, and membership mode completely fixed across all calls.
        _currentUser.Id.Returns(userId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(partnerTenantId);
        _currentUser.TenantId.Returns(partnerTenantId);
        _currentUser.EffectiveTenantId.Returns(partnerTenantId);
        _currentUser.IncludeChildTenants.Returns(false);
        _currentUser.IsImpersonating.Returns(false);
        _currentUser.IsMembershipContext.Returns(true);
        _currentUser.IsPersonalAccessToken.Returns(false);

        // 1. Baseline membership inputs
        _currentUser.Roles.Returns(["COACH"]);
        _currentUser.Permissions.Returns(["crm.leads.view", "crm.deals.view"]);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.leads"] = ["phone"],
            }
        );
        var baseline = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        baseline.IsSuccess.Should().BeTrue();
        baseline.Value.Roles.Select(r => r.RoleCode).Should().Equal(["COACH"]);
        baseline.Value.Permissions.Should().Equal(["crm.leads.view", "crm.deals.view"]);
        baseline.Value.RestrictedFields!["crm.leads"].Should().Equal(["phone"]);

        // 2. Change ONLY RestrictedFields -> cache miss, updated FLS reflected
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.leads"] = ["email", "phone"],
            }
        );
        var flsChanged = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        flsChanged.IsSuccess.Should().BeTrue();
        flsChanged.Value.RestrictedFields!["crm.leads"].Should().Equal(["email", "phone"]);

        // 3. Change ONLY Roles -> cache miss, updated roles reflected
        _currentUser.Roles.Returns(["COACH", "SCOUT"]);
        var rolesChanged = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        rolesChanged.IsSuccess.Should().BeTrue();
        rolesChanged.Value.Roles.Select(r => r.RoleCode).Should().Equal(["COACH", "SCOUT"]);

        // 4. Change ONLY Permissions -> cache miss, updated permissions reflected
        _currentUser.Permissions.Returns(["crm.leads.view"]);
        var permsChanged = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        permsChanged.IsSuccess.Should().BeTrue();
        permsChanged.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // 5. Multi-entry baseline + equivalent reordered/case-varied control -> must hit cache
        _currentUser.Roles.Returns(["BETA", "ALPHA"]);
        _currentUser.Permissions.Returns(["crm.deals.view", "crm.leads.view"]);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.leads"] = ["ssn", "email"],
                ["crm.deals"] = ["margin"],
            }
        );
        var canonicalSeed = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        canonicalSeed.IsSuccess.Should().BeTrue();

        _currentUser.Roles.Returns(["alpha", "BETA"]);
        _currentUser.Permissions.Returns(["CRM.LEADS.VIEW", "crm.deals.view"]);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["CRM.DEALS"] = ["Margin"],
                ["crm.leads"] = ["EMAIL", "ssn"],
            }
        );
        var reorderedHit = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        reorderedHit.IsSuccess.Should().BeTrue();
        reorderedHit.Value.Should().BeEquivalentTo(canonicalSeed.Value);

        // 5 unique fingerprints triggered 5 DB loads; call #6 hit cache.
        await _userRepository.Received(5).GetWithRolesAsync(userId, Arg.Any<CancellationToken>());
    }

    private static Identity.Domain.Entities.User CreateActiveUser(
        Guid userId,
        Guid? tenantId,
        bool isSuperUser
    ) =>
        new()
        {
            Id = userId,
            Username = "principal-test",
            Email = "principal@test.local",
            TenantId = tenantId,
            IsSuperUser = isSuperUser,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = tenantId.HasValue
                ? new Identity.Domain.Entities.Tenant
                {
                    Id = tenantId.Value,
                    Code = "HOME",
                    Name = "Home Club",
                    IsActive = true,
                }
                : null,
        };

    private static UserResponse CreateMappedResponse(
        Guid userId,
        Guid? tenantId,
        bool isSuperUser
    ) =>
        new(
            Id: userId.ToString("N"),
            Username: "principal-test",
            FirstName: "Test",
            LastName: "Principal",
            PhoneNumber: null,
            Email: "principal@test.local",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null,
            Notes: null,
            Roles: [],
            Permissions: [],
            TenantId: tenantId?.ToString("N"),
            TenantName: tenantId.HasValue ? "Home Club" : null,
            IsSuperUser: isSuperUser,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
}

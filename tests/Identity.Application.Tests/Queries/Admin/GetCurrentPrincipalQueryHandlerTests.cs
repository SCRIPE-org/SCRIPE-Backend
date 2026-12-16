using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Queries.Admin;

/// <summary>
/// Unit tests verifying tenant-context parity and cross-tenant boundaries for
/// <see cref="GetCurrentPrincipalQueryHandler"/> across home, drill-down, and membership modes.
/// </summary>
public sealed class GetCurrentPrincipalQueryHandlerTests : IDisposable
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly GetCurrentPrincipalQueryHandler _handler;

    public GetCurrentPrincipalQueryHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new GetCurrentPrincipalQueryHandler(
            _adminRepository,
            _currentUser,
            _mapper,
            _localizer,
            _cache,
            _adminSecurityService,
            _permissionCache
        );
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task Handle_TenantAdminDrillingDownIntoChildTenant_SucceedsUsingHomeClaimTenantId()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(childTenantId);
        _currentUser.TenantId.Returns(childTenantId);
        _currentUser.IsMembershipContext.Returns(false);

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: true);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["admins.view", "tenants.drill_down"],
                    homeTenantId,
                    $"/{homeTenantId}/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: true));

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsSuperAdmin.Should().BeTrue();
        result.Value.Permissions.Should().Equal(["admins.view", "tenants.drill_down"]);
    }

    [Fact]
    public async Task Handle_CrossTenantForgedClaimTenantId_ReturnsUnauthorized()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(foreignTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(foreignTenantId);

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_TenantClaimTargetingPlatformAdmin_ReturnsUnauthorized()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(tenantId);

        var platformAdmin = CreateActiveAdmin(adminId, tenantId: null, isSuperAdmin: true);
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_IsolatesCacheAndScopesPermissionsAndSuperAdmin()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var partnerTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(partnerTenantId);
        _currentUser.TenantId.Returns(partnerTenantId);
        _currentUser.IsMembershipContext.Returns(true);
        _currentUser.Permissions.Returns(["crm.leads.view"]);
        _currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: true);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["admins.view", "roles.manage"],
                    homeTenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: true));

        var membershipResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        membershipResult.IsSuccess.Should().BeTrue();
        membershipResult.Value.IsSuperAdmin.Should().BeFalse();
        membershipResult.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // Switching to drill-down on the same target tenant ID must not hit the membership cache entry.
        _currentUser.IsMembershipContext.Returns(false);
        var drillDownResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        drillDownResult.IsSuccess.Should().BeTrue();
        drillDownResult.Value.IsSuperAdmin.Should().BeTrue();
        drillDownResult.Value.Permissions.Should().Equal(["admins.view", "roles.manage"]);
    }

    [Fact]
    public async Task Handle_PatCaller_IsolatesPermissionsAndCacheAndDoesNotPrimeHomeCache()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: true);

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: true));
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["SUPER_ADMIN"],
                    Permissions: ["admins.manage", "crm.leads.view"],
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
                    IsSystemProtectedAdmin: false
                )
            );

        _currentUser.Id.Returns(adminId);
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
        firstPatResult.Value.IsSuperAdmin.Should().BeFalse();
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
        _currentUser.Permissions.Returns(new[] { "admins.manage" });
        var secondPatResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        secondPatResult.IsSuccess.Should().BeTrue();
        secondPatResult.Value.Permissions.Should().Equal(["admins.manage"]);
    }

    [Fact]
    public async Task Handle_WhenTokenDataRestrictedFieldsEmpty_DoesNotFallBackToStaleValues()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["admins"] = ["staleClaimField"],
            }
        );

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var mappedWithStale = CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: false) with
        {
            RestrictedFields = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase
            )
            {
                ["admins"] = ["staleMappedField"],
            },
        };
        _mapper.Map<AdminResponse>(admin).Returns(mappedWithStale);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["CRM_MANAGER"],
                    Permissions: ["admins.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    IsSystemProtectedAdmin: false
                )
            );

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RestrictedFields.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_PrincipalResponseCacheHelperInvalidation_ForcesFreshReload()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: false));
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["VIEWER"],
                    Permissions: ["admins.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                ),
                new TokenGenerationModel(
                    Roles: ["EDITOR"],
                    Permissions: ["admins.view", "admins.update"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );

        var first = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.Permissions.Should().Equal(["admins.view"]);

        // Without invalidation, cache returns stale first snapshot.
        var cached = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);
        cached.IsSuccess.Should().BeTrue();
        cached.Value.Permissions.Should().Equal(["admins.view"]);

        Identity.Application.Services.PrincipalResponseCacheHelper.InvalidateAdmin(_cache, adminId);

        var reloaded = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        reloaded.IsSuccess.Should().BeTrue();
        reloaded.Value.Permissions.Should().Equal(["admins.view", "admins.update"]);

        Identity.Application.Services.PrincipalResponseCacheHelper.InvalidateAll(_cache);
        await _adminRepository.Received(2).GetWithRolesAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_ReplacesHomeRolesWithSwitchedMembershipRoles()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);

        var mappedWithHomeRoles = CreateMappedResponse(
            adminId,
            homeTenantId,
            isSuperAdmin: false
        ) with
        {
            Roles =
            [
                new AdminRoleResponse(
                    RoleId: Guid.NewGuid().ToString("N"),
                    RoleNameEn: "Home Super Admin",
                    RoleNameAr: "مدير",
                    RoleCode: "HOME_SUPER_ADMIN",
                    TenantId: homeTenantId.ToString("N"),
                    TenantName: "Home Club",
                    InheritToChildren: false,
                    ExpiresAt: null
                ),
            ],
        };

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _mapper.Map<AdminResponse>(admin).Returns(mappedWithHomeRoles);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["HOME_SUPER_ADMIN"],
                    Permissions: ["admins.manage"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );

        _currentUser.Id.Returns(adminId);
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
        result.Value.IsSuperAdmin.Should().BeFalse();
        result.Value.Roles.Select(r => r.RoleCode).Should().Equal(["CRM_REP"]);
        result.Value.Roles.Select(r => r.RoleCode).Should().NotContain("HOME_SUPER_ADMIN");
        result.Value.Roles.Single().Priority.Should().Be(999);
    }

    [Fact]
    public async Task Handle_WhenRealAdminPermissionCacheInvalidatesAdminOrByRole_EvictsVersionedPrincipalCacheEndToEnd()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);

        using var sharedMemoryCache = new MemoryCache(new MemoryCacheOptions());
        var realPermissionCache = new AdminPermissionCache(
            sharedMemoryCache,
            Substitute.For<IServiceProvider>(),
            NullLogger<AdminPermissionCache>.Instance
        );
        var handler = new GetCurrentPrincipalQueryHandler(
            _adminRepository,
            _currentUser,
            _mapper,
            _localizer,
            sharedMemoryCache,
            _adminSecurityService,
            realPermissionCache
        );

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(homeTenantId);
        _currentUser.IsMembershipContext.Returns(false);
        _currentUser.IsPersonalAccessToken.Returns(false);

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: false));
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["CRM_REP"],
                    Permissions: ["crm.leads.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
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
                    IsSystemProtectedAdmin: false
                ),
                new TokenGenerationModel(
                    Roles: ["AUDITOR"],
                    Permissions: ["audit.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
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

        // Admin-specific invalidation bumps admin stamp inside the same shared MemoryCache.
        realPermissionCache.InvalidateAdmin(adminId);
        var afterAdminInvalidate = await handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        afterAdminInvalidate.IsSuccess.Should().BeTrue();
        afterAdminInvalidate
            .Value.Permissions.Should()
            .Equal(["crm.leads.view", "crm.opportunities.approve"]);
        afterAdminInvalidate.Value.RestrictedFields.Should().ContainKey("crm.opportunities");

        // Role-wide invalidation bumps global stamp and evicts every admin principal entry.
        realPermissionCache.InvalidateByRole(Guid.NewGuid());
        var afterRoleInvalidate = await handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        afterRoleInvalidate.IsSuccess.Should().BeTrue();
        afterRoleInvalidate.Value.Permissions.Should().Equal(["audit.view"]);
        afterRoleInvalidate.Value.RestrictedFields.Should().BeEmpty();
        await _adminRepository.Received(3).GetWithRolesAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_InvalidatesOnRestrictedFieldsRolesOrPermissionsChange_AndHitsOnReorderedEquivalentInputs()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var partnerTenantId = Guid.NewGuid();
        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);

        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: false));
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["HOME_VIEWER"],
                    Permissions: ["admins.view"],
                    TenantId: homeTenantId,
                    HierarchyPath: null,
                    RestrictedFields: new Dictionary<string, List<string>>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PermissionScopes: new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase
                    ),
                    IsSystemProtectedAdmin: false
                )
            );

        // Keep admin, tenant, hierarchy, impersonation, and membership mode completely fixed across all calls.
        _currentUser.Id.Returns(adminId);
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
        await _adminRepository.Received(5).GetWithRolesAsync(adminId, Arg.Any<CancellationToken>());
    }

    private static Identity.Domain.Entities.Admin CreateActiveAdmin(
        Guid adminId,
        Guid? tenantId,
        bool isSuperAdmin
    ) =>
        new()
        {
            Id = adminId,
            Username = "principal-test",
            Email = "principal@test.local",
            TenantId = tenantId,
            IsSuperAdmin = isSuperAdmin,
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

    private static AdminResponse CreateMappedResponse(
        Guid adminId,
        Guid? tenantId,
        bool isSuperAdmin
    ) =>
        new(
            Id: adminId.ToString("N"),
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
            IsSuperAdmin: isSuperAdmin,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
}

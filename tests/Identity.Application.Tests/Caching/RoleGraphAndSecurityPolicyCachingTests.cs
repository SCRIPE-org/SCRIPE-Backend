using System.Data.Common;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Features;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Events;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Caching;

/// <summary>
/// Regression tests verifying:
/// 1. <see cref="AdminRepository.GetWithRolesAsync"/> collapses unused group/grant/delegation lookups
///    and caches <c>TenantPermissions</c> so warm reads execute &lt;= 3 SQL commands on real SQLite,
///    while hydrating full <c>UserGroup</c>, <c>ScopeGrant</c>, <c>OperationalScopeGrant</c>, and
///    <c>AdminDelegation</c> graphs even under <c>ICurrentUser.TenantId == null</c> pre-auth context.
/// 2. <see cref="TenantPermissionManager"/> and <see cref="UpdateTenantPermissionsCommandHandler"/>
///    immediately evict cached tenant entitlements across mutated and cascaded tenants.
/// 3. <see cref="SecurityPolicyService"/> caches inherited settings projections under
///    <c>TenantSettings:</c>, respects live <see cref="IFeatureChecker"/> updates, and evicts across
///    hierarchy descendants on <see cref="TenantSettingsChangedEvent"/>.
/// 4. <see cref="AuthOriginPolicyEvaluator"/> caches custom-domain origin lookups aligned with
///    <see cref="VerifiedOriginEvaluator"/> eviction.
/// </summary>
public sealed class RoleGraphAndSecurityPolicyCachingTests : IDisposable
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());
    private readonly MemoryCacheService _cacheService;

    public RoleGraphAndSecurityPolicyCachingTests()
    {
        _cacheService = new MemoryCacheService(
            _memoryCache,
            NullLogger<MemoryCacheService>.Instance
        );
    }

    public void Dispose() => _memoryCache.Dispose();

    private sealed class SqlCommandCountingInterceptor : DbCommandInterceptor
    {
        public int CommandCount { get; private set; }

        public void Reset() => CommandCount = 0;

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result
        )
        {
            CommandCount++;
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            CommandCount++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static SqlServerIdentityDbContext CreateSqliteContext(
        SqliteConnection connection,
        ICurrentUser currentUser,
        params IInterceptor[] interceptors
    )
    {
        var builder = new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlite(
            connection
        );
        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        return new SqlServerIdentityDbContext(
            builder.Options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );
    }

    [Fact]
    public async Task GetWithRolesAsync_Sqlite_WarmCacheExecutesAtMostThreeQueries_AndLoadsFullGraphWhenPresent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var simpleAdminId = Guid.NewGuid();
        var complexAdminId = Guid.NewGuid();
        var grantorId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var groupRoleId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        var preAuthUser = Substitute.For<ICurrentUser>();
        preAuthUser.TenantId.Returns((Guid?)null);

        await using (var seed = CreateSqliteContext(connection, preAuthUser))
        {
            await seed.Database.EnsureCreatedAsync();

            var tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club Alpha",
                Code = "CLUB_ALPHA",
                IsActive = true,
            };
            var permission = new Permission
            {
                Id = permId,
                Resource = "crm.leads",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            };
            var role = new Role
            {
                Id = roleId,
                TenantId = tenantId,
                Code = "STAFF",
                NameEn = "Staff",
                NameAr = "موظف",
                Priority = 10,
                IsActive = true,
            };
            var groupRole = new Role
            {
                Id = groupRoleId,
                TenantId = tenantId,
                Code = "GROUP_EXTRA",
                NameEn = "Group Extra",
                NameAr = "مجموعة إضافية",
                Priority = 20,
                IsActive = true,
            };
            var group = new UserGroup
            {
                Id = groupId,
                TenantId = tenantId,
                Code = "OPS_GRP",
                NameEn = "Ops Group",
                NameAr = "مجموعة العمليات",
                IsActive = true,
            };

            seed.Tenants.Add(tenant);
            seed.Permissions.Add(permission);
            seed.TenantPermissions.Add(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permId,
                    IsActive = true,
                }
            );
            seed.Roles.AddRange(role, groupRole);
            seed.RolePermissions.AddRange(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = permId,
                    IsActive = true,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = groupRoleId,
                    PermissionId = permId,
                    IsActive = true,
                }
            );
            seed.Users.AddRange(
                new global::Identity.Domain.Entities.User
                {
                    Id = simpleAdminId,
                    TenantId = tenantId,
                    Username = "simple.admin",
                    Email = "simple@alpha.test",
                    PasswordHash = "hash",
                    IsActive = true,
                    IsAccountActivated = true,
                },
                new global::Identity.Domain.Entities.User
                {
                    Id = complexAdminId,
                    TenantId = tenantId,
                    Username = "complex.admin",
                    Email = "complex@alpha.test",
                    PasswordHash = "hash",
                    IsActive = true,
                    IsAccountActivated = true,
                },
                new global::Identity.Domain.Entities.User
                {
                    Id = grantorId,
                    TenantId = tenantId,
                    Username = "grantor.admin",
                    Email = "grantor@alpha.test",
                    PasswordHash = "hash",
                    IsProtected = true,
                    IsSuperAdmin = false,
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
            seed.AdminRoles.AddRange(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = simpleAdminId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    IsActive = true,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = complexAdminId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    IsActive = true,
                },
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = grantorId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    IsActive = true,
                }
            );
            seed.UserGroups.Add(group);
            seed.UserGroupRoles.Add(
                new UserGroupRole
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = groupId,
                    RoleId = groupRoleId,
                }
            );
            seed.UserGroupRestrictions.Add(
                new UserGroupRestriction
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = groupId,
                    PermissionCode = "crm.leads.view",
                    RestrictedFieldsJson = """["phone"]""",
                }
            );
            seed.AdminUserGroups.Add(
                new UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    AdminId = complexAdminId,
                    UserGroupId = groupId,
                }
            );
            seed.ScopeGrants.Add(
                new ScopeGrant
                {
                    Id = Guid.NewGuid(),
                    AdminId = complexAdminId,
                    TenantId = tenantId,
                    PermissionId = permId,
                    Scope = "hierarchy",
                    Reason = "Ops oversight",
                    GrantedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(2),
                    GrantedByAdminId = grantorId,
                }
            );
            seed.OperationalScopeGrants.Add(
                new OperationalScopeGrant
                {
                    Id = Guid.NewGuid(),
                    AdminId = complexAdminId,
                    TenantId = tenantId,
                    TargetKind = OperationalScopeTargetKind.Branch,
                    TargetId = Guid.NewGuid(),
                    GrantedAt = DateTime.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTime.UtcNow.AddHours(2),
                    GrantedByAdminId = grantorId,
                }
            );
            seed.Set<UserDelegation>()
                .Add(
                    new UserDelegation
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PrincipalAdminId = grantorId,
                        DelegateAdminId = complexAdminId,
                        DelegateDisplayName = "Complex Admin",
                        DelegationType = "VacationActingAs",
                        GrantedScopesJson = """["crm.leads.view"]""",
                        Justification = "Acting cover",
                        StartsAtUtc = DateTime.UtcNow.AddMinutes(-5),
                        ExpiresAtUtc = DateTime.UtcNow.AddHours(2),
                    }
                );
            await seed.SaveChangesAsync();
        }

        var counter = new SqlCommandCountingInterceptor();
        await using var actDb = CreateSqliteContext(connection, preAuthUser, counter);
        var repo = new UserRepository(actDb, preAuthUser, _cacheService);

        // Cold read primes TenantPermissions cache -> 4 SQL statements total
        var coldSimple = await repo.GetWithRolesAsync(simpleAdminId);
        coldSimple.Should().NotBeNull();
        coldSimple!.AdminRoles.Should().HaveCount(1);
        coldSimple.Tenant!.TenantPermissions.Should().HaveCount(1);
        counter.CommandCount.Should().BeLessThanOrEqualTo(4);

        // Warm read skips TenantPermissions, UserGroups, ScopeGrants, OpScopeGrants, Delegations -> <= 3 SQL
        counter.Reset();
        var warmSimple = await repo.GetWithRolesAsync(simpleAdminId);
        warmSimple.Should().NotBeNull();
        warmSimple!.Tenant!.TenantPermissions.Should().HaveCount(1);
        warmSimple.AdminRoles.Should().HaveCount(1);
        counter.CommandCount.Should().BeLessThanOrEqualTo(3);

        // Complex admin under null TenantId still resolves all 4 EXISTS flags cleanly on real SQLite
        var complex = await repo.GetWithRolesAsync(complexAdminId);
        complex.Should().NotBeNull();
        complex!
            .AdminRoles.Select(r => r.Role.Code)
            .Should()
            .BeEquivalentTo(["STAFF", "GROUP_EXTRA"]);
        complex.GroupRestrictions.Should().ContainSingle(g => g.PermissionCode == "crm.leads.view");
        complex.ActiveScopeGrants.Should().HaveCount(1);
        complex.ActiveOperationalScopeGrants.Should().HaveCount(1);
        complex.ActiveDelegatedPermissions.Should().Contain("crm.leads.view");
    }

    [Fact]
    public async Task TenantEntitlementsCache_IsIsolatedPerTenant_AndEvictedImmediatelyOnMutationOrSync()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var childA = Guid.NewGuid();
        var perm1 = Guid.NewGuid();
        var perm2 = Guid.NewGuid();

        // Tenant A & B entitlements stay strictly isolated
        await _cacheService.SetAsync(
            UserRepository.BuildTenantEntitlementsCacheKey(tenantA),
            new UserRepository.CachedTenantPermissionList([
                new UserRepository.CachedTenantPermissionItem(
                    Guid.NewGuid(),
                    tenantA,
                    perm1,
                    true,
                    false,
                    "crm",
                    "view",
                    false
                ),
            ])
        );
        await _cacheService.SetAsync(
            UserRepository.BuildTenantEntitlementsCacheKey(childA),
            new UserRepository.CachedTenantPermissionList([
                new UserRepository.CachedTenantPermissionItem(
                    Guid.NewGuid(),
                    childA,
                    perm1,
                    true,
                    false,
                    "crm",
                    "view",
                    false
                ),
            ])
        );
        await _cacheService.SetAsync(
            UserRepository.BuildTenantEntitlementsCacheKey(tenantB),
            new UserRepository.CachedTenantPermissionList([
                new UserRepository.CachedTenantPermissionItem(
                    Guid.NewGuid(),
                    tenantB,
                    perm2,
                    true,
                    false,
                    "hrms",
                    "view",
                    false
                ),
            ])
        );

        // 1. Subscription/module permission sync evicts only tenantA
        var tpRepo = Substitute.For<ITenantPermissionRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var rpRepo = Substitute.For<IRolePermissionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        tpRepo
            .GetPermissionIdsForTenantAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns([perm1]);
        permRepo.GetAllModuleTaggedIdsAsync(Arg.Any<CancellationToken>()).Returns([perm1]);
        var manager = new TenantPermissionManager(
            tpRepo,
            permRepo,
            rpRepo,
            uow,
            NullLogger<TenantPermissionManager>.Instance,
            cacheService: _cacheService
        );

        await manager.SyncPermissionsForModulesAsync(
            tenantA,
            [],
            new Dictionary<string, string>(),
            Guid.NewGuid()
        );

        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(tenantA)))
            .Should()
            .BeFalse();
        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(tenantB)))
            .Should()
            .BeTrue();

        // Re-seed tenantA then verify UpdateTenantPermissionsCommandHandler evicts tenantA + cascaded childA, never tenantB
        await _cacheService.SetAsync(
            UserRepository.BuildTenantEntitlementsCacheKey(tenantA),
            new UserRepository.CachedTenantPermissionList([])
        );
        var tenantRepo = Substitute.For<ITenantRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var idUow = Substitute.For<IIdentityUnitOfWork>();
        var scopeSvc = Substitute.For<IDataScopeService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var audit = Substitute.For<IAuditService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var publisher = Substitute.For<IPublisher>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());

        ids.Decrypt("enc-ta").Returns(tenantA);
        ids.TryDecrypt("enc-ta").Returns(tenantA);
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(tenantA).Returns(true);
        currentUser.TenantId.Returns((Guid?)null);
        tenantRepo
            .GetByIdAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantA,
                    Name = "Alpha",
                    Code = "ALPHA",
                }
            );
        tenantRepo
            .GetDirectChildIdsAsync(
                Arg.Is<IEnumerable<Guid>>(parentIds => parentIds.Contains(tenantA)),
                Arg.Any<CancellationToken>()
            )
            .Returns([childA]);
        tenantRepo
            .GetDirectChildIdsAsync(
                Arg.Is<IEnumerable<Guid>>(parentIds => !parentIds.Contains(tenantA)),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        scopeSvc
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        tpRepo
            .GetByTenantIdAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns([
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    PermissionId = perm1,
                },
            ]);
        tpRepo
            .FilterTenantIdsHavingAnyPermissionsAsync(
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<List<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([childA]);
        permRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                ci.Arg<IEnumerable<Guid>>()
                    .Distinct()
                    .Select(id => new Permission
                    {
                        Id = id,
                        Resource = "crm",
                        Action = "view",
                    })
                    .ToList()
            );
        idUow
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task>>()(ci.Arg<CancellationToken>()));

        var cmdHandler = new UpdateTenantPermissionsCommandHandler(
            tenantRepo,
            permRepo,
            tpRepo,
            rolePermRepo,
            ids,
            idUow,
            scopeSvc,
            currentUser,
            audit,
            permCache,
            publisher,
            localizer,
            cacheService: _cacheService
        );

        var res = await cmdHandler.Handle(
            new UpdateTenantPermissionsCommand("enc-ta", []),
            CancellationToken.None
        );
        res.IsSuccess.Should()
            .BeTrue(
                res.IsFailure
                    ? $"{res.Error.Code}: {res.Error.Message} | calls: {string.Join(",", tenantRepo.ReceivedCalls().Select(c => c.GetMethodInfo().Name))} | {string.Join(",", permRepo.ReceivedCalls().Select(c => c.GetMethodInfo().Name))} | {string.Join(",", ids.ReceivedCalls().Select(c => c.GetMethodInfo().Name))}"
                    : string.Empty
            );
        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(tenantA)))
            .Should()
            .BeFalse();
        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(childA)))
            .Should()
            .BeFalse();
        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(tenantB)))
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task SecurityPolicyService_CachesInheritedSettings_HonorsLiveFeatureOverrides_AndEvictsDescendants()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy.GetDescendantIdsAsync(parentId, Arg.Any<CancellationToken>()).Returns([childId]);

        var minLengthFeature = 10;
        featureChecker
            .GetLimitAsync(
                childId,
                "Identity.PasswordPolicy.MinLength",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => minLengthFeature);
        featureChecker
            .IsEnabledAsync(childId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var parentSettings = new TenantSettings
        {
            TenantId = parentId,
            PasswordMinLength = 12,
            PasswordExpiryDays = 90,
            Require2FA = true,
        };

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = childId,
                    Name = "Child",
                    Code = "CHILD",
                    ParentTenantId = parentId,
                    Settings = null,
                }
            );
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = parentId,
                    Name = "Parent",
                    Code = "PARENT",
                    Settings = parentSettings,
                }
            );

        var sut = new SecurityPolicyService(
            tenantRepo,
            featureChecker,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            Microsoft.Extensions.Options.Options.Create(new JwtOptions()),
            Microsoft.Extensions.Options.Options.Create(new VerificationSettings()),
            NullLogger<SecurityPolicyService>.Instance,
            cacheService: _cacheService
        );

        var first = await sut.GetEffectivePolicyAsync(childId);
        first.Password.MinLength.Should().Be(12);
        first.Password.ExpiryDays.Should().Be(90);
        first.Mfa.Require2FA.Should().BeTrue();
        await tenantRepo
            .Received(1)
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>());
        await tenantRepo
            .Received(1)
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>());

        // Second call uses cached settings (0 DB hits) while applying updated live feature floor
        minLengthFeature = 16;
        var second = await sut.GetEffectivePolicyAsync(childId);
        second.Password.MinLength.Should().Be(16);
        await tenantRepo
            .Received(1)
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>());

        // Parent TenantSettingsChangedEvent invalidates child's TenantSettings cache immediately
        parentSettings.PasswordExpiryDays = 30;
        var invHandler = new TenantSettingsChangedCacheInvalidationHandler(
            _cacheService,
            hierarchy
        );
        await invHandler.Handle(
            new DomainEventNotification<TenantSettingsChangedEvent>(
                new TenantSettingsChangedEvent(parentId, Guid.NewGuid())
            ),
            CancellationToken.None
        );

        var afterParentEdit = await sut.GetEffectivePolicyAsync(childId);
        afterParentEdit.Password.ExpiryDays.Should().Be(30);
        await tenantRepo
            .Received(2)
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuthOriginPolicyEvaluator_CachesCustomDomainLookup_AndEvictsImmediatelyOnDomainEviction()
    {
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Club Custom",
            Code = "CUSTOM",
            IsActive = true,
        };
        var activeDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = "portal.clubcustom.org",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = tenant,
        };

        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.clubcustom.org", Arg.Any<CancellationToken>())
            .Returns(activeDomain, (TenantDomain?)null);

        var evaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            cache: _cacheService
        );
        var originVerifier = new VerifiedOriginEvaluator(
            domainRepo,
            _cacheService,
            Microsoft.Extensions.Options.Options.Create(new CentralFederationOptions()),
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            Substitute.For<Microsoft.Extensions.Hosting.IHostEnvironment>()
        );

        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://portal.clubcustom.org",
                tenantId,
                "CUSTOM",
                isAdmin: true
            )
        )
            .Should()
            .BeNull();
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://portal.clubcustom.org",
                tenantId,
                "CUSTOM",
                isAdmin: true
            )
        )
            .Should()
            .BeNull();

        await domainRepo
            .Received(1)
            .GetActiveVerifiedByDomainAsync("portal.clubcustom.org", Arg.Any<CancellationToken>());

        // Evict domain -> subsequent refresh immediately re-queries DB and rejects unregistered host
        await originVerifier.EvictDomainAsync("portal.clubcustom.org");
        var afterEviction = await evaluator.ValidateRefreshOriginAsync(
            "https://portal.clubcustom.org",
            tenantId,
            "CUSTOM",
            isAdmin: true
        );
        afterEviction.Should().NotBeNull();
        afterEviction!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        await domainRepo
            .Received(2)
            .GetActiveVerifiedByDomainAsync("portal.clubcustom.org", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SecurityPolicyService_ParentOnlyPrefixEviction_ImmediatelyTightensInheritingChildPolicy()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(childId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var parentSettings = new TenantSettings
        {
            TenantId = parentId,
            PasswordMinLength = 8,
            LoginLockoutThreshold = 10,
            Require2FA = false,
        };

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = childId,
                    Name = "Child Club",
                    Code = "CHILD2",
                    ParentTenantId = parentId,
                    Settings = null,
                }
            );
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = parentId,
                    Name = "Parent Org",
                    Code = "PARENT2",
                    Settings = parentSettings,
                }
            );

        var sut = new SecurityPolicyService(
            tenantRepo,
            featureChecker,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions()),
            Microsoft.Extensions.Options.Options.Create(new JwtOptions()),
            Microsoft.Extensions.Options.Options.Create(new VerificationSettings()),
            NullLogger<SecurityPolicyService>.Instance,
            cacheService: _cacheService
        );

        var initial = await sut.GetEffectivePolicyAsync(childId);
        initial.Password.MinLength.Should().Be(8);
        initial.Lockout.MaxAttempts.Should().Be(10);
        initial.Mfa.Require2FA.Should().BeFalse();

        // Simulate self-service or rollback CachingBehavior eviction strictly under t={parentId}:TenantSettings:
        // WITHOUT publishing TenantSettingsChangedEvent or evicting t={childId}:TenantSettings:.
        parentSettings.PasswordMinLength = 14;
        parentSettings.LoginLockoutThreshold = 3;
        parentSettings.Require2FA = true;
        await _cacheService.RemoveByPrefixAsync(
            TenantCacheScope.BuildScopedPrefix(parentId, "TenantSettings:")
        );

        (
            await _cacheService.ExistsAsync(
                SecurityPolicyService.BuildTenantSettingsNodeCacheKey(childId)
            )
        )
            .Should()
            .BeTrue();

        var tightened = await sut.GetEffectivePolicyAsync(childId);
        tightened.Password.MinLength.Should().Be(14);
        tightened.Lockout.MaxAttempts.Should().Be(3);
        tightened.Mfa.Require2FA.Should().BeTrue();

        // Child node stayed cached (1 DB hit); only parent node was re-read (2 DB hits).
        await tenantRepo
            .Received(1)
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>());
        await tenantRepo
            .Received(2)
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantCommandHandler_PlatformAdminContext_EvictsScopedTenantSettingsAndDescendants()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();

        await _cacheService.SetAsync(
            TenantCacheScope.BuildScopedPrefix(parentId, "Tenant:Detail"),
            "parent"
        );
        await _cacheService.SetAsync(
            SecurityPolicyService.BuildTenantSettingsNodeCacheKey(parentId),
            new SecurityPolicyService.CachedTenantSettingsNode(
                null,
                SecurityPolicyService.CachedEffectiveSecuritySettings.Empty
            )
        );
        await _cacheService.SetAsync(
            TenantCacheScope.BuildScopedPrefix(childId, "Tenant:Detail"),
            "child"
        );
        await _cacheService.SetAsync(
            SecurityPolicyService.BuildTenantSettingsNodeCacheKey(childId),
            new SecurityPolicyService.CachedTenantSettingsNode(
                parentId,
                SecurityPolicyService.CachedEffectiveSecuritySettings.Empty
            )
        );
        await _cacheService.SetAsync(
            SecurityPolicyService.BuildTenantSettingsNodeCacheKey(otherTenantId),
            new SecurityPolicyService.CachedTenantSettingsNode(
                null,
                SecurityPolicyService.CachedEffectiveSecuritySettings.Empty
            )
        );

        var tenantRepo = Substitute.For<ITenantRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var scopeSvc = Substitute.For<IDataScopeService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var currentUser = Substitute.For<ICurrentUser>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        ids.TryDecrypt("enc-parent").Returns(parentId);
        // Platform admin context: EffectiveTenantId == null (CachingBehavior cannot scope)
        currentUser.EffectiveTenantId.Returns((Guid?)null);
        currentUser.IncludeChildTenants.Returns(false);
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(parentId).Returns(true);
        scopeSvc
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var parentTenant = new Tenant
        {
            Id = parentId,
            Name = "Parent Old",
            Code = "PAR",
            IsActive = true,
        };
        tenantRepo.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(parentTenant);
        tenantRepo.GetDescendantIdsAsync(parentId, Arg.Any<CancellationToken>()).Returns([childId]);

        var handler = new UpdateTenantCommandHandler(
            tenantRepo,
            ids,
            uow,
            scopeSvc,
            permCache,
            currentUser,
            localizer,
            cacheService: _cacheService
        );

        var result = await handler.Handle(
            new UpdateTenantCommand("enc-parent", "Parent Updated", null, null, true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        (
            await _cacheService.ExistsAsync(
                TenantCacheScope.BuildScopedPrefix(parentId, "Tenant:Detail")
            )
        )
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                SecurityPolicyService.BuildTenantSettingsNodeCacheKey(parentId)
            )
        )
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                TenantCacheScope.BuildScopedPrefix(childId, "Tenant:Detail")
            )
        )
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                SecurityPolicyService.BuildTenantSettingsNodeCacheKey(childId)
            )
        )
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                SecurityPolicyService.BuildTenantSettingsNodeCacheKey(otherTenantId)
            )
        )
            .Should()
            .BeTrue();
    }
}

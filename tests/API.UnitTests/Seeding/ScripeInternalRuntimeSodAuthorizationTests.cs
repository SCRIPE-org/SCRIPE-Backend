using System.Reflection;
using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Services;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Seeding;

/// <summary>
/// Runtime Separation-of-Duties (SoD) authorization boundary tests across the seeded
/// 16-role / 10-group <c>SCRIPE</c> internal tenant matrix using live
/// <see cref="PermissionAuthorizationHandler"/> evaluation.
/// </summary>
public sealed class ScripeInternalRuntimeSodAuthorizationTests
{
    [Fact]
    public async Task Seeded16RolesAnd10Groups_EnforceRuntimeSodBoundariesThroughPermissionAuthorizationHandler()
    {
        var dbName = $"ScripeRuntimeSod_{Guid.NewGuid():N}";
        await using var sp = BuildSeedServiceProvider(dbName);
        var permProviders = DiscoverProviders<IModulePermissionProvider>();
        var menuProviders = DiscoverProviders<IModuleMenuProvider>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();
        var hasher = sp.GetRequiredService<IPasswordHasher>();

        await using (var scope = sp.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var catalogPerms = await PermissionSeeder.SyncFromProvidersAsync(
                db,
                permProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
            await ScripeInternalTenantSeeder.SyncAsync(
                db,
                hasher,
                config,
                null,
                NullLogger.Instance,
                CancellationToken.None
            );
            await RoleAndUserSeeder.SyncAsync(
                db,
                hasher,
                catalogPerms,
                NullLogger.Instance,
                CancellationToken.None,
                permProviders,
                config
            );
            await WorkspaceSeeder.SyncAsync(
                db,
                menuProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
            await MenuItemSeeder.SyncFromProvidersAsync(
                db,
                menuProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        await new IdentityDevDataSeeder().SeedDevAsync(sp);

        await using var verifyScope = sp.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var scripeTenant = await verifyDb
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);

        var roles = await verifyDb
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .Where(r => r.TenantId == scripeTenant.Id && !r.IsDeleted && r.IsActive)
            .ToListAsync();

        roles.Should().HaveCount(16);

        var groups = await verifyDb
            .UserGroups.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(g => g.UserGroupRoles)
            .Include(g => g.UserGroupRestrictions)
            .Where(g => g.TenantId == scripeTenant.Id && !g.IsDeleted && g.IsActive)
            .ToListAsync();

        groups.Should().HaveCount(10);
        var piiGroup = groups.Single(g =>
            g.NameEn.Contains("PII", StringComparison.OrdinalIgnoreCase)
        );
        piiGroup.UserGroupRoles.Where(r => !r.IsDeleted).Should().BeEmpty();
        piiGroup.UserGroupRestrictions.Where(r => !r.IsDeleted).Should().HaveCount(5);

        // Zero PlatformOnly permissions and zero all_tenants scope overrides across all 16 roles
        foreach (var role in roles)
        {
            var activeGrants = role
                .RolePermissions.Where(rp => !rp.IsDeleted && rp.IsActive)
                .ToList();
            activeGrants.Should().OnlyContain(rp => !rp.Permission.PlatformOnly);
            activeGrants
                .Should()
                .NotContain(rp =>
                    string.Equals(
                        rp.ScopeOverride,
                        "all_tenants",
                        StringComparison.OrdinalIgnoreCase
                    )
                );
        }

        var catalog = new PermissionCatalogCache(permProviders);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(scripeTenant.Id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        async Task<bool> EvaluateRolePermissionAsync(string roleCode, string permissionCode)
        {
            var role = roles.Single(r => r.Code == roleCode);
            var userId = Guid.NewGuid();
            var grantSet = role
                .RolePermissions.Where(rp => !rp.IsDeleted && rp.IsActive)
                .Select(rp => rp.Permission.PermissionCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var permCache = Substitute.For<IUserPermissionCache>();
            permCache
                .GetIsSystemProtectedUserAsync(userId, Arg.Any<CancellationToken>())
                .Returns(false);
            permCache.GetPermissionsAsync(userId, Arg.Any<CancellationToken>()).Returns(grantSet);
            permCache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>()).Returns([]);

            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new("principal_type", "user"),
                        new("operational_user", "true"),
                        new(ClaimTypes.NameIdentifier, userId.ToString()),
                        new("tenantId", scripeTenant.Id.ToString()),
                    ],
                    "Bearer"
                )
            );
            var httpContext = new DefaultHttpContext { User = principal };
            var ctx = new AuthorizationHandlerContext(
                [new PermissionRequiredAttribute(permissionCode)],
                principal,
                httpContext
            );
            var handler = new PermissionAuthorizationHandler(permCache, featureChecker, catalog);
            await ((IAuthorizationHandler)handler).HandleAsync(ctx);
            return ctx.HasSucceeded;
        }

        // SOD-01: FIN_ACCT cannot approve refunds or override catalog prices; FIN_CTRL holds both
        (await EvaluateRolePermissionAsync("T_SCRIPE_FIN_ACCT", "finance.payments.view"))
            .Should()
            .BeTrue();
        (await EvaluateRolePermissionAsync("T_SCRIPE_FIN_ACCT", "finance.refunds.approve"))
            .Should()
            .BeFalse();
        (
            await EvaluateRolePermissionAsync(
                "T_SCRIPE_FIN_ACCT",
                "catalog-pricing.override-price.manage"
            )
        )
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_FIN_CTRL", "finance.refunds.approve"))
            .Should()
            .BeTrue();
        (
            await EvaluateRolePermissionAsync(
                "T_SCRIPE_FIN_CTRL",
                "catalog-pricing.override-price.manage"
            )
        )
            .Should()
            .BeTrue();

        // SOD-04: VENUE_COORD cannot override venue scope or mutate/delete facilities
        (await EvaluateRolePermissionAsync("T_SCRIPE_VENUE_COORD", "reservations.view"))
            .Should()
            .BeTrue();
        (await EvaluateRolePermissionAsync("T_SCRIPE_VENUE_COORD", "venue.scope.override"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_VENUE_COORD", "facilities.create"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_VENUE_COORD", "facilities.update"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_VENUE_COORD", "facilities.delete"))
            .Should()
            .BeFalse();

        // SOD-07: IT_SEC cannot impersonate, create/delete tenants, export audit, or write CRM/Finance
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "security.view"))
            .Should()
            .BeTrue();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "users.impersonate"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "tenants.delete")).Should().BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "tenants.cascade_delete"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "audit.export")).Should().BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "crm.leads.create"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_IT_SEC", "finance.refunds.approve"))
            .Should()
            .BeFalse();

        // AUDITOR: read-only assurance (+ profile.update self-service), zero operational mutations/exports/impersonation
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "audit.view"))
            .Should()
            .BeTrue();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "profile.update")).Should().BeTrue();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "audit.export")).Should().BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "users.create")).Should().BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "users.impersonate"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "crm.leads.create"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "crm.opportunities.close"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "finance.payments.create"))
            .Should()
            .BeFalse();
        (await EvaluateRolePermissionAsync("T_SCRIPE_AUDITOR", "employment-records.delete"))
            .Should()
            .BeFalse();
    }

    private static ServiceProvider BuildSeedServiceProvider(string dbName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions()
        ));
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(ci => $"HASHED::{ci.Arg<string>()}");
        services.AddSingleton(hasher);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");
        services.AddSingleton(idEncryption);
        return services.BuildServiceProvider();
    }

    private static IReadOnlyList<T> DiscoverProviders<T>()
        where T : class
    {
        var root = typeof(global::API.Extensions.ModuleRegistration).Assembly;
        var loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase)
        {
            [root.GetName().Name!] = root,
        };
        var queue = new Queue<Assembly>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var r in cur.GetReferencedAssemblies())
            {
                if (
                    r.Name is null
                    || loaded.ContainsKey(r.Name)
                    || r.Name.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                    || r.Name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                    || r.Name.StartsWith("AstraFlow", StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                try
                {
                    var asm = Assembly.Load(r);
                    loaded[r.Name] = asm;
                    queue.Enqueue(asm);
                }
                catch
                {
                    // Ignore non-module runtime assemblies
                }
            }
        }

        return loaded
            .Values.SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(T).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (T)Activator.CreateInstance(t)!)
            .ToList();
    }
}

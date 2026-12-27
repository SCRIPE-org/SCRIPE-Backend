using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class IdentityDevDataSeederOperationalScopeGrantTests
{
    [Fact]
    public async Task SeedDevAsync_IsIdempotent_AndGrantsSwitchableTenantContextToPersistedSuperUserAndOpsUser()
    {
        var dbName = $"IdentityDevSeed_{Guid.NewGuid():N}";
        var persistedSuperUserId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            var superUserRole = new Role
            {
                Id = Guid.NewGuid(),
                Code = "SYSTEM_SUPER_USER",
                NameEn = "System Super User",
                NameAr = "مدير النظام الخارق",
                IsSystem = true,
                IsActive = true,
            };
            var drillDownPerm = new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "tenants",
                Action = "drill_down",
                NameEn = "Drill Down",
                NameAr = "تبديل السياق",
            };
            var preExistingSuperUser = new global::Identity.Domain.Entities.User
            {
                Id = persistedSuperUserId,
                Username = "superadmin",
                Email = "admin-seif@scripe.org",
                FirstName = "Super",
                LastName = "User",
                PasswordHash = "initial-hash",
                IsActive = true,
                IsProtected = true,
                IsSuperUser = true,
                IsAccountActivated = true,
            };
            setupCtx.Roles.Add(superUserRole);
            setupCtx.Permissions.Add(drillDownPerm);
            setupCtx.RolePermissions.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = superUserRole.Id,
                    PermissionId = drillDownPerm.Id,
                    ScopeOverride = "all_tenants",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                }
            );
            setupCtx.Users.Add(preExistingSuperUser);
            setupCtx.UserRoles.Add(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = persistedSuperUserId,
                    RoleId = superUserRole.Id,
                    IsActive = true,
                }
            );
            await setupCtx.SaveChangesAsync();
        }

        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-dev-password");

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => IdentityTestDbContextFactory.Create(tenantId: null, dbName));
        services.AddSingleton(passwordHasher);
        services.AddSingleton(idEncryption);
        await using var serviceProvider = services.BuildServiceProvider();

        var seeder = new IdentityDevDataSeeder();

        // Run dev seeding twice to verify zero duplicates and clean idempotency.
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);

        var opsUser = await verifyCtx
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Email == "opsadmin@scripe-dev.local");
        opsUser.Should().NotBeNull();

        var activeGrants = await verifyCtx
            .OperationalScopeGrants.IgnoreQueryFilters()
            .Where(g =>
                g.TargetKind == OperationalScopeTargetKind.TenantContext
                && !g.IsDeleted
                && !g.IsRevoked
            )
            .ToListAsync();

        var expectedTenantIds = DevSeedConstants.AllTenantIds;
        activeGrants.Should().HaveCount(expectedTenantIds.Count * 2);
        activeGrants
            .Where(g => g.UserId == persistedSuperUserId)
            .Select(g => g.TenantId)
            .Should()
            .BeEquivalentTo(expectedTenantIds, options => options.IgnoringCollectionOrder());
        activeGrants
            .Where(g => g.UserId == opsUser!.Id)
            .Select(g => g.TenantId)
            .Should()
            .BeEquivalentTo(expectedTenantIds, options => options.IgnoringCollectionOrder());
        activeGrants
            .Should()
            .OnlyContain(g => g.ExpiresAt.HasValue && g.ExpiresAt.Value > DateTime.UtcNow);
        activeGrants.Should().OnlyContain(g => g.TargetId == g.TenantId);

        // Non-drill-down platform personas remain strictly isolated with zero OperationalScopeGrant rows.
        activeGrants
            .Should()
            .NotContain(g => g.UserId == DevSeedConstants.PlatformAuditorUserId);
        activeGrants.Should().NotContain(g => g.UserId == DevSeedConstants.PlatformSupportUserId);

        // Verify GetSwitchableTenantsQueryHandler + TenantContextGrantVerifier discover all dev tenants cleanly.
        var tenantRepo = new TenantRepository(verifyCtx);
        var grantRepo = new OperationalScopeGrantRepository(verifyCtx);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var hierarchy = new TenantHierarchyService(tenantRepo, cache);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var superUser = Substitute.For<ICurrentUser>();
        superUser.Id.Returns(persistedSuperUserId);
        superUser.IsSystemProtectedUser.Returns(true);
        superUser.HasPermission("tenants.drill_down").Returns(true);
        superUser.ClaimTenantId.Returns((Guid?)null);

        var superHandler = new GetSwitchableTenantsQueryHandler(
            tenantRepo,
            hierarchy,
            grantRepo,
            ids,
            superUser,
            localizer
        );
        var superSwitchable = await superHandler.Handle(
            new GetSwitchableTenantsQuery(),
            CancellationToken.None
        );
        superSwitchable.IsSuccess.Should().BeTrue();
        superSwitchable
            .Value.Items.Select(t => t.Code)
            .Should()
            .BeEquivalentTo(["AHLY", "CITY", "FALCON", "APEX", "COMMUNITY", "ACFC"], options =>
                options.IgnoringCollectionOrder()
            );

        var opsCustomerAccount = Substitute.For<ICurrentUser>();
        opsCustomerAccount.Id.Returns(opsUser!.Id);
        opsCustomerAccount.IsSystemProtectedUser.Returns(false);
        opsCustomerAccount.HasPermission("tenants.drill_down").Returns(true);
        opsCustomerAccount.ClaimTenantId.Returns((Guid?)null);

        var opsHandler = new GetSwitchableTenantsQueryHandler(
            tenantRepo,
            hierarchy,
            grantRepo,
            ids,
            opsCustomerAccount,
            localizer
        );
        var opsSwitchable = await opsHandler.Handle(
            new GetSwitchableTenantsQuery(),
            CancellationToken.None
        );
        opsSwitchable.IsSuccess.Should().BeTrue();
        opsSwitchable
            .Value.Items.Select(t => t.Code)
            .Should()
            .BeEquivalentTo(["AHLY", "CITY", "FALCON", "APEX", "COMMUNITY", "ACFC"], options =>
                options.IgnoringCollectionOrder()
            );

        var userRepo = new UserRepository(verifyCtx, superUser);
        var verifier = new TenantContextGrantVerifier(userRepo, grantRepo);
        (await verifier.HasActiveGrantAsync(persistedSuperUserId, DevSeedConstants.AhlyTenantId))
            .Should()
            .BeTrue();
        (await verifier.HasActiveGrantAsync(persistedSuperUserId, DevSeedConstants.CityTenantId))
            .Should()
            .BeTrue();
        (
            await grantRepo.HasActiveTenantContextGrantAsync(
                opsUser.Id,
                DevSeedConstants.AhlyTenantId
            )
        )
            .Should()
            .BeTrue();
        (
            await grantRepo.HasActiveTenantContextGrantAsync(
                opsUser.Id,
                DevSeedConstants.CityTenantId
            )
        )
            .Should()
            .BeTrue();
    }
}

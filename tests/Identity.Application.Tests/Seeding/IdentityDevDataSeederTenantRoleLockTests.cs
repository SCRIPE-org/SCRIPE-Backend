using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Seeding;

/// <summary>
/// Regression suite for <see cref="IdentityDevDataSeeder"/> tenant permission pool and role
/// permission syncing under PostgreSQL/SQLite Guardian triggers (<c>TR_GUARDIAN_ROLEPERM_INSERT</c>):
/// excludes <c>PlatformOnly</c> permissions and temporarily unlocks locked Tenant Super Admin roles.
/// </summary>
public sealed class IdentityDevDataSeederTenantRoleLockTests
{
    [Fact]
    public async Task SeedDevAsync_UnderGuardianTriggers_ExcludesPlatformOnlyAndSafelyUpdatesLockedSuperAdminRoleIdempotently()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var dbOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        var sysUser = Substitute.For<ICurrentUser>();
        sysUser.IsSystemProtectedAdmin.Returns(true);
        sysUser.TenantId.Returns((Guid?)null);

        var platformOnlyNonSystemPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "editions",
            Action = "view",
            NameEn = "View Editions",
            NameAr = "عرض الباقات",
            PlatformOnly = true,
        };
        var platformOnlySystemPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "System.Audit",
            Action = "read",
            NameEn = "Read System Audit",
            NameAr = "قراءة سجل النظام",
            PlatformOnly = true,
        };
        var tenantFeaturePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "finance.receivables",
            Action = "view",
            NameEn = "View Receivables",
            NameAr = "عرض المستحقات",
            PlatformOnly = false,
        };

        var lockedAhlySuperRoleId = Guid.NewGuid();

        await using (
            var initCtx = new SqlServerIdentityDbContext(
                dbOptions,
                new DatabaseOptions { Provider = "SqlServer" },
                sysUser
            )
        )
        {
            await initCtx.Database.EnsureCreatedAsync();
            await GuardianTriggerSeeder.EnsureAsync(
                initCtx,
                NullLogger.Instance,
                CancellationToken.None
            );

            initCtx.Permissions.AddRange(
                platformOnlyNonSystemPerm,
                platformOnlySystemPerm,
                tenantFeaturePerm
            );
            initCtx.Tenants.Add(
                new Tenant
                {
                    Id = DevSeedConstants.AhlyTenantId,
                    Name = "Al-Ahly SC",
                    Code = "AHLY",
                    IsActive = true,
                }
            );
            initCtx.Roles.Add(
                new Role
                {
                    Id = lockedAhlySuperRoleId,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    Code = "T_AHLY_SA",
                    NameEn = "Super Admin - AHLY",
                    NameAr = "المدير الأعلى - AHLY",
                    IsTenantSuperAdmin = true,
                    IsPermissionLocked = true,
                    IsActive = true,
                    IsDeletable = false,
                }
            );
            await initCtx.SaveChangesAsync();
        }

        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-dev-password");

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            dbOptions,
            new DatabaseOptions { Provider = "SqlServer" },
            sysUser
        ));
        services.AddSingleton(passwordHasher);
        services.AddSingleton(idEncryption);
        await using var serviceProvider = services.BuildServiceProvider();

        var seeder = new IdentityDevDataSeeder();

        // Execute twice: first run inserts missing tenant perm under active TR_GUARDIAN_ROLEPERM_INSERT
        // trigger; second run confirms full idempotency with zero duplicates or trigger failures.
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = new SqlServerIdentityDbContext(
            dbOptions,
            new DatabaseOptions { Provider = "SqlServer" },
            sysUser
        );

        var ahlyTenantPermIds = await verifyCtx
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == DevSeedConstants.AhlyTenantId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        ahlyTenantPermIds.Should().Contain(tenantFeaturePerm.Id);
        ahlyTenantPermIds.Should().NotContain(platformOnlyNonSystemPerm.Id);
        ahlyTenantPermIds.Should().NotContain(platformOnlySystemPerm.Id);

        var ahlySuperRole = await verifyCtx
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(r => r.Id == lockedAhlySuperRoleId);
        ahlySuperRole.IsPermissionLocked.Should().BeTrue();

        var ahlySuperRolePermIds = await verifyCtx
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == lockedAhlySuperRoleId && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        ahlySuperRolePermIds.Should().ContainSingle().Which.Should().Be(tenantFeaturePerm.Id);
    }

    [Fact]
    public async Task SeedDevAsync_InMemoryProvider_ExcludesPlatformOnlyAndPreservesLockedRoleFlag()
    {
        var dbName = $"IdentityDevSeedRoleLock_{Guid.NewGuid():N}";
        var platformOnlyNonSystemPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "commissions",
            Action = "view",
            NameEn = "View Commissions",
            NameAr = "عرض العمولات",
            PlatformOnly = true,
        };
        var tenantFeaturePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "catalog-pricing.offerings",
            Action = "view",
            NameEn = "View Offerings",
            NameAr = "عرض العروض",
            PlatformOnly = false,
        };
        var lockedApexRoleId = Guid.NewGuid();

        await using (var initCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            initCtx.Permissions.AddRange(platformOnlyNonSystemPerm, tenantFeaturePerm);
            initCtx.Tenants.Add(
                new Tenant
                {
                    Id = DevSeedConstants.ApexTenantId,
                    Name = "Apex Sports",
                    Code = "APEX",
                    IsActive = true,
                }
            );
            initCtx.Roles.Add(
                new Role
                {
                    Id = lockedApexRoleId,
                    TenantId = DevSeedConstants.ApexTenantId,
                    Code = "T_APEX_SA",
                    NameEn = "Super Admin - APEX",
                    NameAr = "المدير الأعلى - APEX",
                    IsTenantSuperAdmin = true,
                    IsPermissionLocked = true,
                    IsActive = true,
                    IsDeletable = false,
                }
            );
            await initCtx.SaveChangesAsync();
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
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var apexSuperRole = await verifyCtx
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(r => r.Id == lockedApexRoleId);
        apexSuperRole.IsPermissionLocked.Should().BeTrue();

        var apexRolePermIds = await verifyCtx
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == lockedApexRoleId && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        apexRolePermIds.Should().ContainSingle().Which.Should().Be(tenantFeaturePerm.Id);
    }
}

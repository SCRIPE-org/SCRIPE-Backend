using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Verifies that <see cref="RoleAndAdminSeeder.SyncAsync"/> preserves Edition-scoped
/// <see cref="TenantPermission"/> pools for commercial tenants across restarts rather than
/// clobbering them with all non-platform catalog permissions.
/// </summary>
public sealed class RoleAndAdminSeederTenantEditionPreservationTests
{
    [Fact]
    public async Task SyncAsync_CommercialTenantWithEditionPool_DoesNotClobberTenantPermissions()
    {
        var dbName = $"SeederEditionPreserve_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        await using var db = new SqlServerIdentityDbContext(options, new DatabaseOptions());
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(ci => $"H::{ci.Arg<string>()}");

        var starterPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "read",
            NameEn = "Read Leads",
            NameAr = "قراءة",
            IsActive = true,
            PlatformOnly = false,
        };
        var enterprisePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.grants",
            Action = "manage",
            NameEn = "Manage Grants",
            NameAr = "منح",
            IsActive = true,
            PlatformOnly = false,
        };
        db.Permissions.AddRange(starterPerm, enterprisePerm);

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Code = "STARTER_CLUB",
            Name = "Starter Club",
            Kind = TenantKind.Customer,
            EditionName = "sports-starter",
            IsActive = true,
        };
        db.Tenants.Add(tenant);

        // Edition-scoped pool contains ONLY starterPerm (never enterprisePerm)
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                PermissionId = starterPerm.Id,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );

        var tenantSuperAdmin = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            Code = "STARTER_CLUB_SUPER_ADMIN",
            NameEn = "Tenant Super Admin",
            NameAr = "مشرف",
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        db.Roles.Add(tenantSuperAdmin);
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["SeedDatabase:SuperAdminInitialPassword"] = "TestBootstrap!2026",
                }
            )
            .Build();
        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Development);

        await RoleAndAdminSeeder.SyncAsync(
            db,
            hasher,
            [starterPerm, enterprisePerm],
            NullLogger.Instance,
            CancellationToken.None,
            configuration: config,
            hostEnvironment: hostEnv
        );

        var finalTenantPermIds = await db
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == tenant.Id && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();

        finalTenantPermIds.Should().ContainSingle().Which.Should().Be(starterPerm.Id);

        var rolePermIds = await db
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == tenantSuperAdmin.Id && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();

        rolePermIds.Should().ContainSingle().Which.Should().Be(starterPerm.Id);
    }
}

using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Infrastructure.DataExchange;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

public sealed class AssignRoleToAdminPersistenceTests
{
    [Fact]
    public async Task Handle_ShouldPersistNewAdminRoleWithClientGuid_WithoutDbUpdateConcurrencyException()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.CanAccessTenant(tenantId).Returns(true);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (
            var seedDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Al-Ahly Sporting Club",
                    Code = "AHLY",
                }
            );
            seedDb.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "ahly_clerk",
                    Email = "clerk@ahly.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                }
            );
            seedDb.Roles.Add(
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    NameEn = "Evening Desk Clerk - AHLY",
                    NameAr = "موظف استقبال مسائي",
                    Code = "T_AHLY_EVENING_DESK",
                    Priority = 50,
                    IsActive = true,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            var adminRepo = new UserRepository(db, currentUser);
            var roleRepo = new RoleRepository(db);
            var tenantRepo = new TenantRepository(db);
            var unitOfWork = new IdentityUnitOfWork(db);

            var idEncryption = Substitute.For<IIdEncryptionService>();
            idEncryption.TryDecrypt("enc-admin").Returns(adminId);
            idEncryption.TryDecrypt("enc-role").Returns(roleId);
            idEncryption.TryDecrypt("enc-tenant").Returns(tenantId);

            var dataScope = Substitute.For<IDataScopeService>();
            dataScope
                .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantId]));

            var auditService = Substitute.For<IRoleAuditService>();
            var permissionCache = Substitute.For<IAdminPermissionCache>();
            var localizer = Substitute.For<ILocalizer>();
            localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
            localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.notFound");

            var handler = new AssignRoleToUserCommandHandler(
                adminRepo,
                roleRepo,
                tenantRepo,
                idEncryption,
                currentUser,
                dataScope,
                unitOfWork,
                auditService,
                permissionCache,
                localizer
            );

            var expiresAt = DateTime.UtcNow.AddDays(7);
            var result = await handler.Handle(
                new AssignRoleToUserCommand(
                    "enc-admin",
                    "enc-role",
                    "enc-tenant",
                    InheritToChildren: true,
                    ExpiresAt: expiresAt
                ),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            result.Value.Should().BeTrue();
        }

        await using var verifyDb = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );
        var persisted = await verifyDb
            .AdminRoles.AsNoTracking()
            .SingleAsync(ar => ar.AdminId == adminId && ar.RoleId == roleId);
        persisted.Id.Should().NotBe(Guid.Empty);
        persisted.TenantId.Should().Be(tenantId);
        persisted.InheritToChildren.Should().BeTrue();
        persisted.IsActive.Should().BeTrue();
        persisted.AssignedBy.Should().Be(callerId);
    }

    [Fact]
    public async Task AdminDataExchangeUpdate_ShouldAddRoleAndGroupToTrackedAdmin_WithoutDbUpdateConcurrencyException()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(actorId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (
            var seedDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Al-Ahly Sporting Club",
                    Code = "AHLY",
                }
            );
            seedDb.Users.AddRange(
                new global::Identity.Domain.Entities.User
                {
                    Id = actorId,
                    TenantId = tenantId,
                    Username = "ahly_actor",
                    Email = "actor@ahly.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsSuperAdmin = true,
                },
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "ahly_staff",
                    Email = "staff@ahly.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                }
            );
            seedDb.Roles.Add(
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    NameEn = "Desk Clerk",
                    NameAr = "موظف",
                    Code = "DESK_CLERK",
                    Priority = 50,
                    IsActive = true,
                }
            );
            seedDb.UserGroups.Add(
                new UserGroup
                {
                    Id = groupId,
                    TenantId = tenantId,
                    NameEn = "Front Desk",
                    NameAr = "الاستقبال",
                    Code = "FRONT_DESK",
                    IsActive = true,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            var localizer = Substitute.For<ILocalizer>();
            localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

            var provider = new AdminDataExchangeProvider(
                db,
                new RoleRepository(db),
                new UserRepository(db, currentUser),
                currentUser,
                Substitute.For<IPasswordHasher>(),
                Substitute.For<IEmailSender>(),
                Substitute.For<ITenantUrlResolver>(),
                localizer,
                NullLogger<AdminDataExchangeProvider>.Instance,
                Substitute.For<IEmailQueue>()
            );

            var ctx = new DataExchangeExecutionContext(
                TenantId: tenantId,
                ActorUserId: actorId,
                JobId: Guid.NewGuid(),
                Mode: DataExchangeImportMode.Update,
                MappedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "Email",
                    "RoleCodes",
                    "UserGroupCodes",
                },
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                CancellationToken: CancellationToken.None
            );

            var row = new DataExchangeRowPayload(
                "Admins",
                2,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Email"] = "staff@ahly.test",
                    ["RoleCodes"] = "DESK_CLERK",
                    ["UserGroupCodes"] = "FRONT_DESK",
                },
                new()
            );

            var result = await provider.ExecuteChunkAsync([row], ctx);
            result.Outcomes.Should().ContainSingle().Which.Success.Should().BeTrue();
        }

        await using var verifyDb = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );
        (
            await verifyDb
                .AdminRoles.AsNoTracking()
                .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == roleId)
        )
            .Should()
            .BeTrue();
        (
            await verifyDb
                .AdminUserGroups.AsNoTracking()
                .AnyAsync(aug => aug.AdminId == adminId && aug.UserGroupId == groupId)
        )
            .Should()
            .BeTrue();
    }
}

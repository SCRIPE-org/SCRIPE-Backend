using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.DataExchange;

/// <summary>
/// Regression tests ensuring <see cref="AdminDataExchangeProvider"/> never exposes cross-tenant or
/// platform SuperAdmin existence/immutability oracles during bulk import lookups, while still
/// tracking and persisting legitimate same-tenant administrator updates.
/// </summary>
public sealed class AdminImportCrossTenantOracleTests
{
    [Fact]
    public async Task ExecuteChunkAsync_CrossTenantAndSuperAdminTargets_NeverLeakExistenceOrImmutabilityOracles_AndSameTenantUpdatePersists()
    {
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var actorAId = Guid.NewGuid();
        var tenantAAdminId = Guid.NewGuid();
        var tenantBAdminId = Guid.NewGuid();
        var superAdminId = Guid.NewGuid();

        await using var db = IdentityTestDbContextFactory.Create(tenantAId);

        db.Tenants.AddRange(
            new Tenant
            {
                Id = tenantAId,
                Code = "alpha",
                Name = "Alpha Club",
                IsActive = true,
            },
            new Tenant
            {
                Id = tenantBId,
                Code = "beta",
                Name = "Beta Club",
                IsActive = true,
            }
        );

        var permView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "admins",
            Action = "view",
            NameEn = "View Admins",
            IsActive = true,
        };
        db.Permissions.Add(permView);

        var roleA = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            Code = "ALPHA_MANAGER",
            NameEn = "Alpha Manager",
            NameAr = "مدير ألفا",
            Priority = 10,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permView.Id,
                    Permission = permView,
                },
            ],
        };
        var roleAJunior = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantAId,
            Code = "ALPHA_STAFF",
            NameEn = "Alpha Staff",
            NameAr = "موظف ألفا",
            Priority = 50,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permView.Id,
                    Permission = permView,
                },
            ],
        };
        db.Roles.AddRange(roleA, roleAJunior);

        var actorA = new global::Identity.Domain.Entities.User
        {
            Id = actorAId,
            TenantId = tenantAId,
            Username = "alpha_actor",
            Email = "actor@alpha.club",
            PasswordHash = "HASH",
            IsActive = true,
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantAId,
                    RoleId = roleA.Id,
                    Role = roleA,
                    IsActive = true,
                },
            ],
        };

        var sameTenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = tenantAAdminId,
            TenantId = tenantAId,
            Username = "alpha_target",
            Email = "target@alpha.club",
            FirstName = "Before",
            PasswordHash = "HASH",
            IsActive = true,
        };

        // Foreign tenant admin whose Username happens to collide with alpha's prefixed format
        var foreignTenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = tenantBAdminId,
            TenantId = tenantBId,
            Username = "alpha_foreign_collision",
            Email = "foreign@beta.club",
            PasswordHash = "HASH",
            IsActive = true,
        };

        // Platform SuperAdmin (TenantId == null, IsProtected == true)
        var platformSuperAdmin = new global::Identity.Domain.Entities.User
        {
            Id = superAdminId,
            TenantId = null,
            Username = "alpha_super_collision",
            Email = "root@scripe.platform",
            PasswordHash = "HASH",
            IsSuperAdmin = true,
            IsProtected = true,
            IsActive = true,
        };

        db.Users.AddRange(actorA, sameTenantAdmin, foreignTenantAdmin, platformSuperAdmin);
        await db.SaveChangesAsync();

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(actorAId, Arg.Any<CancellationToken>()).Returns(actorA);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(actorAId);
        currentUser.TenantId.Returns(tenantAId);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));

        var provider = new AdminDataExchangeProvider(
            db,
            roleRepo,
            adminRepo,
            currentUser,
            hasher,
            emailSender,
            urlResolver,
            localizer,
            NullLogger<AdminDataExchangeProvider>.Instance
        );

        // 1. Update mode targeting SuperAdmin ID, Tenant B ID, and colliding cross-tenant Username must ALL fail identically as RECORD_NOT_FOUND (never PROTECTED_ADMIN_IMMUTABLE),
        //    while targeting same-tenant Admin ID persists tracked updates!
        var updateCtx = new DataExchangeExecutionContext(
            TenantId: tenantAId,
            ActorUserId: actorAId,
            JobId: Guid.NewGuid(),
            Mode: DataExchangeImportMode.Update,
            MappedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Id",
                "Username",
                "Email",
                "FirstName",
                "RoleCodes",
            },
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

        var updateRows = new[]
        {
            new DataExchangeRowPayload(
                "Admins",
                2,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Id"] = superAdminId.ToString(),
                    ["FirstName"] = "ProbeSuper",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                3,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Id"] = tenantBAdminId.ToString(),
                    ["FirstName"] = "ProbeTenantB",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                4,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = "foreign_collision",
                    ["FirstName"] = "ProbeUsername",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                5,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Id"] = tenantAAdminId.ToString(),
                    ["FirstName"] = "AfterUpdated",
                    ["RoleCodes"] = "ALPHA_STAFF",
                },
                new()
            ),
        };

        var updateRes = await provider.ExecuteChunkAsync(updateRows, updateCtx);

        updateRes.Outcomes.Single(o => o.RowNumber == 2).ErrorCode.Should().Be("RECORD_NOT_FOUND");
        updateRes.Outcomes.Single(o => o.RowNumber == 3).ErrorCode.Should().Be("RECORD_NOT_FOUND");
        updateRes.Outcomes.Single(o => o.RowNumber == 4).ErrorCode.Should().Be("RECORD_NOT_FOUND");

        var sameTenantOutcome = updateRes.Outcomes.Single(o => o.RowNumber == 5);
        sameTenantOutcome.Success.Should().BeTrue();
        sameTenantOutcome.EntityId.Should().Be(tenantAAdminId);

        db.ChangeTracker.Clear();
        var reloadedSameTenant = await db
            .Users.IgnoreQueryFilters()
            .Include(a => a.AdminRoles)
            .SingleAsync(a => a.Id == tenantAAdminId);
        reloadedSameTenant.FirstName.Should().Be("AfterUpdated");
        reloadedSameTenant
            .AdminRoles.Where(ar => !ar.IsDeleted && ar.IsActive)
            .Select(ar => ar.RoleId)
            .Should()
            .ContainSingle()
            .Which.Should()
            .Be(roleAJunior.Id);

        // 2. Insert mode with cross-tenant email & colliding cross-tenant/SuperAdmin username must not emit DUPLICATE_NATURAL_KEY / PROTECTED_ADMIN_IMMUTABLE / UNIQUE_CONSTRAINT_UNAVAILABLE
        var insertCtx = new DataExchangeExecutionContext(
            TenantId: tenantAId,
            ActorUserId: actorAId,
            JobId: Guid.NewGuid(),
            Mode: DataExchangeImportMode.Insert,
            MappedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Id",
                "Username",
                "Email",
                "RoleCodes",
            },
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

        var insertRows = new[]
        {
            new DataExchangeRowPayload(
                "Admins",
                2,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Id"] = superAdminId.ToString(),
                    ["Username"] = "super_collision",
                    ["Email"] = "root@scripe.platform",
                    ["RoleCodes"] = "ALPHA_STAFF",
                },
                new()
            ),
            new DataExchangeRowPayload(
                "Admins",
                3,
                null,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Id"] = tenantBAdminId.ToString(),
                    ["Username"] = "beta_user_new",
                    ["Email"] = "foreign@beta.club",
                    ["RoleCodes"] = "ALPHA_STAFF",
                },
                new()
            ),
        };

        var insertRes = await provider.ExecuteChunkAsync(insertRows, insertCtx);
        insertRes
            .Outcomes.Should()
            .OnlyContain(o =>
                o.Success
                && o.ErrorCode != "PROTECTED_ADMIN_IMMUTABLE"
                && o.ErrorCode != "DUPLICATE_NATURAL_KEY"
                && o.ErrorCode != "UNIQUE_CONSTRAINT_UNAVAILABLE"
            );
    }
}

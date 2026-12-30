using AstraFlow.Assertions;
using Core.Application.Localization;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Services;

public sealed class UserReaderTests
{
    private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
    private readonly UserReader _reader;

    public UserReaderTests()
    {
        _reader = new UserReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var operationalUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "user1",
            Email = "admin1@example.com",
        };
        _repository.GetByIdAsync(operationalUser.Id, Arg.Any<CancellationToken>()).Returns(operationalUser);

        var result = await _reader.GetByIdAsync(tenantId, operationalUser.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(operationalUser.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.Username.Should().Be("user1");
        result.Value.Email.Should().Be("admin1@example.com");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentUser_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _repository
            .GetByIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        var result = await _reader.GetByIdAsync(tenantId, userId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_UserBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var foreignUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = foreignTenantId,
            Username = "foreign-user",
            Email = "foreign@example.com",
        };
        _repository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(foreignUser);
        _repository
            .GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            userId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult
            .Error.Should()
            .Be(
                absentResult.Error,
                "a foreign operationalUser and a non-existent one must be enumeration-safe: identical to the caller"
            );
    }

    [Fact]
    public async Task GetByIdAsync_SystemUserWithNoTenant_ReturnsNotFound()
    {
        // A system user (TenantId null) can never match a caller-supplied concrete
        // tenantId, so it is never resolvable through this tenant-scoped reader.
        var callerTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var systemUser = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = null,
            Username = "system-user",
            Email = "system@example.com",
            IsSuperUser = true,
        };
        _repository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(systemUser);

        var result = await _reader.GetByIdAsync(callerTenantId, userId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetUsersWithPermissionAsync_HandlesMultiSegmentPermissions_DropsMagicRoleCodes_AndFailsClosedWithoutBranchGrants()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();

        await using var context = IdentityTestDbContextFactory.Create(tenantId);

        var permSportsView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "sports-core.sports",
            Action = "view",
            NameEn = "View Sports",
            NameAr = "عرض الرياضات",
            Category = "SportsCore",
        };
        var permBranchOverride = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "branches",
            Action = "scope-override",
            NameEn = "Override Branch Scope",
            NameAr = "تجاوز نطاق الفروع",
            Category = "OrganizationCore",
        };
        context.Permissions.AddRange(permSportsView, permBranchOverride);

        // Role with magic legacy code "TENANT_USER" MUST NOT receive permissions without explicit RolePermission.
        var magicRoleNoPerms = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "TENANT_USER",
            NameEn = "Tenant User Magic",
            NameAr = "مدير",
            IsActive = true,
        };
        var branchOperatorRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "BRANCH_COACH",
            NameEn = "Branch Coach",
            NameAr = "مدرب",
            IsActive = true,
        };
        var overrideDirectorRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "ACADEMY_DIRECTOR",
            NameEn = "Director",
            NameAr = "مدير الأكاديمية",
            IsActive = true,
        };
        context.Roles.AddRange(magicRoleNoPerms, branchOperatorRole, overrideDirectorRole);

        context.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = branchOperatorRole.Id,
                PermissionId = permSportsView.Id,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = overrideDirectorRole.Id,
                PermissionId = permSportsView.Id,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = overrideDirectorRole.Id,
                PermissionId = permBranchOverride.Id,
                IsActive = true,
            }
        );

        var magicOnlyUser = CreateUser(tenantId, "magic");
        var zeroGrantOperator = CreateUser(tenantId, "zerogrant");
        var siteOnlyOperator = CreateUser(tenantId, "siteonly");
        var branchAOperator = CreateUser(tenantId, "branchA");
        var revokedBranchOperator = CreateUser(tenantId, "revoked");
        var directorWithOverride = CreateUser(tenantId, "director");
        var protectedOwner = CreateUser(tenantId, "owner", isProtected: true);
        var foreignBranchAUser = CreateUser(otherTenantId, "foreign");

        context.Users.AddRange(
            magicOnlyUser,
            zeroGrantOperator,
            siteOnlyOperator,
            branchAOperator,
            revokedBranchOperator,
            directorWithOverride,
            protectedOwner,
            foreignBranchAUser
        );

        context.UserRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = magicOnlyUser.Id,
                RoleId = magicRoleNoPerms.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = zeroGrantOperator.Id,
                RoleId = branchOperatorRole.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = siteOnlyOperator.Id,
                RoleId = branchOperatorRole.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = branchAOperator.Id,
                RoleId = branchOperatorRole.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = revokedBranchOperator.Id,
                RoleId = branchOperatorRole.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = directorWithOverride.Id,
                RoleId = overrideDirectorRole.Id,
                TenantId = tenantId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = foreignBranchAUser.Id,
                RoleId = overrideDirectorRole.Id,
                TenantId = otherTenantId,
                IsActive = true,
            }
        );

        context.OperationalScopeGrants.AddRange(
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = branchAOperator.Id,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = branchA,
                GrantedByUserId = protectedOwner.Id,
                GrantedAt = DateTime.UtcNow.AddDays(-1),
            },
            // Non-branch Site grant targeting the same GUID must NOT unlock branch scope.
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = siteOnlyOperator.Id,
                TargetKind = OperationalScopeTargetKind.Site,
                TargetId = branchA,
                GrantedByUserId = protectedOwner.Id,
                GrantedAt = DateTime.UtcNow.AddDays(-1),
            },
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = revokedBranchOperator.Id,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = branchA,
                GrantedByUserId = protectedOwner.Id,
                GrantedAt = DateTime.UtcNow.AddDays(-2),
                IsRevoked = true,
            }
        );

        await context.SaveChangesAsync();

        var reader = new UserReader(_repository, context);

        var tenantWide = await reader.GetUsersWithPermissionAsync(
            tenantId,
            "sports-core.sports.view"
        );
        tenantWide
            .Select(a => a.UserId)
            .Should()
            .BeEquivalentTo([
                zeroGrantOperator.Id,
                siteOnlyOperator.Id,
                branchAOperator.Id,
                revokedBranchOperator.Id,
                directorWithOverride.Id,
                protectedOwner.Id,
            ]);

        var branchAScoped = await reader.GetUsersWithPermissionAsync(
            tenantId,
            "sports-core.sports.view",
            branchId: branchA
        );
        branchAScoped
            .Select(a => a.UserId)
            .Should()
            .BeEquivalentTo([branchAOperator.Id, directorWithOverride.Id, protectedOwner.Id]);

        var branchBScoped = await reader.GetUsersWithPermissionAsync(
            tenantId,
            "sports-core.sports.view",
            branchId: branchB
        );
        branchBScoped
            .Select(a => a.UserId)
            .Should()
            .BeEquivalentTo([directorWithOverride.Id, protectedOwner.Id]);

        var overrideScoped = await reader.GetUsersWithPermissionAsync(
            tenantId,
            "branches.scope-override",
            branchId: branchB
        );
        overrideScoped
            .Select(a => a.UserId)
            .Should()
            .BeEquivalentTo([directorWithOverride.Id, protectedOwner.Id]);
    }

    [Fact]
    public async Task GetUnambiguousOperationalUserIdsAsync_ExcludesAmbiguousAndIneligibleIds()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(tenantId);

        var onlyUser = CreateUser(tenantId, "only-user");
        var both = CreateUser(tenantId, "both");
        var deletedCustomer = CreateUser(tenantId, "deleted-customer");
        var inactiveCustomer = CreateUser(tenantId, "inactive-customer");
        var foreignCustomer = CreateUser(tenantId, "foreign-customer");
        var inactiveUser = CreateUser(tenantId, "inactive-user");
        inactiveUser.IsActive = false;
        var deletedUser = CreateUser(tenantId, "deleted-user");
        deletedUser.IsDeleted = true;
        var foreignUser = CreateUser(foreignTenantId, "foreign-user");
        var customerOnlyId = Guid.NewGuid();
        var missingId = Guid.NewGuid();

        context.Users.AddRange(
            onlyUser,
            both,
            deletedCustomer,
            inactiveCustomer,
            foreignCustomer,
            inactiveUser,
            deletedUser,
            foreignUser
        );
        context.CustomerAccounts.AddRange(
            CreateCustomer(both.Id, tenantId, "both"),
            CreateCustomer(deletedCustomer.Id, tenantId, "deleted", isDeleted: true),
            CreateCustomer(inactiveCustomer.Id, tenantId, "inactive", isActive: false),
            CreateCustomer(foreignCustomer.Id, foreignTenantId, "foreign"),
            CreateCustomer(customerOnlyId, tenantId, "customer-only")
        );
        await context.SaveChangesAsync();

        var reader = new UserReader(_repository, context);
        var result = await reader.GetUnambiguousOperationalUserIdsAsync(
            tenantId,
            [
                onlyUser.Id,
                onlyUser.Id,
                both.Id,
                deletedCustomer.Id,
                inactiveCustomer.Id,
                foreignCustomer.Id,
                inactiveUser.Id,
                deletedUser.Id,
                foreignUser.Id,
                customerOnlyId,
                missingId,
                Guid.Empty,
            ]
        );

        Assert.Equal(2, result.Count);
        Assert.Contains(onlyUser.Id, result);
        Assert.Contains(foreignCustomer.Id, result);
    }

    [Fact]
    public async Task GetUnambiguousOperationalUserIdsAsync_FailsClosedOnMissingInputs()
    {
        var tenantId = Guid.NewGuid();
        var id = Guid.NewGuid();
        Assert.Empty(await _reader.GetUnambiguousOperationalUserIdsAsync(tenantId, [id]));

        await using var context = IdentityTestDbContextFactory.Create(tenantId);
        var reader = new UserReader(_repository, context);
        Assert.Empty(await reader.GetUnambiguousOperationalUserIdsAsync(Guid.Empty, [id]));
        Assert.Empty(await reader.GetUnambiguousOperationalUserIdsAsync(tenantId, []));
    }

    [Fact]
    public async Task GetUnambiguousOperationalUserIdsAsync_RejectsAmbientTenantMismatch()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var databaseName = Guid.NewGuid().ToString("N");
        var user = CreateUser(tenantId, "ambient-scope");
        await using (var seedContext = IdentityTestDbContextFactory.Create(tenantId, databaseName))
        {
            seedContext.Users.Add(user);
            await seedContext.SaveChangesAsync();
        }

        await using var foreignContext = IdentityTestDbContextFactory.Create(
            foreignTenantId,
            databaseName
        );
        var reader = new UserReader(_repository, foreignContext);
        Assert.Empty(await reader.GetUnambiguousOperationalUserIdsAsync(tenantId, [user.Id]));
    }

    [Fact]
    public async Task GetUnambiguousOperationalUserIdsAsync_HandlesMoreThanOneBatch()
    {
        var tenantId = Guid.NewGuid();
        await using var context = IdentityTestDbContextFactory.Create(tenantId);
        var users = Enumerable
            .Range(0, 501)
            .Select(i => CreateUser(tenantId, $"batch-{i}"))
            .ToArray();
        context.Users.AddRange(users);
        context.CustomerAccounts.Add(CreateCustomer(users[500].Id, tenantId, "batch-collision"));
        await context.SaveChangesAsync();

        var result = await new UserReader(
            _repository,
            context
        ).GetUnambiguousOperationalUserIdsAsync(tenantId, users.Select(user => user.Id).ToArray());

        Assert.Equal(500, result.Count);
        Assert.DoesNotContain(users[500].Id, result);
        Assert.All(users.Take(500), user => Assert.Contains(user.Id, result));
    }

    private static CustomerAccount CreateCustomer(
        Guid id,
        Guid tenantId,
        string suffix,
        bool isDeleted = false,
        bool isActive = true
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            Username = $"customer-{suffix}",
            PasswordHash = "hash",
            IsDeleted = isDeleted,
            IsActive = isActive,
        };

    private static global::Identity.Domain.Entities.User CreateUser(
        Guid tenantId,
        string suffix,
        bool isProtected = false
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"adm-{suffix}",
            Email = $"{suffix}@example.test",
            PasswordHash = "hash",
            IsActive = true,
            IsProtected = isProtected,
        };
}

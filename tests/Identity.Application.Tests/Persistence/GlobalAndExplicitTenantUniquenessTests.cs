using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Regression tests verifying global operational username uniqueness and explicit-tenant role code
/// uniqueness pre-checks bypass ambient EF Core tenant query filters correctly.
/// </summary>
public sealed class GlobalAndExplicitTenantUniquenessTests
{
    [Fact]
    public async Task OperationalUsernameExistsAsync_ChecksGloballyAcrossTenants_IgnoringAmbientFilterAndExcludingSoftDeleted()
    {
        var dbName = $"OperationalUsernameGlobal_{Guid.NewGuid():N}";
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var activeUserId = Guid.NewGuid();
        var deletedUserId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setupCtx.Users.AddRange(
                new global::Identity.Domain.Entities.User
                {
                    Id = activeUserId,
                    TenantId = tenantA,
                    Username = "ahly_coach",
                    Email = "coach@ahly.test",
                    PasswordHash = "hash",
                    IsActive = true,
                },
                new global::Identity.Domain.Entities.User
                {
                    Id = deletedUserId,
                    TenantId = tenantA,
                    Username = "ahly_deleted",
                    Email = "deleted@ahly.test",
                    PasswordHash = "hash",
                    IsActive = false,
                    IsDeleted = true,
                }
            );
            await setupCtx.SaveChangesAsync();
        }

        // Caller operating in Tenant B (or Platform scope null) must still see Tenant A's username.
        await using var tenantBContext = IdentityTestDbContextFactory.Create(tenantB, dbName);
        var currentUserB = Substitute.For<ICurrentUser>();
        currentUserB.TenantId.Returns(tenantB);
        var repoB = new UserRepository(tenantBContext, currentUserB);

        (await repoB.UsernameExistsAsync("ahly_coach")).Should().BeTrue();
        (await repoB.UsernameExistsAsync("ahly_coach", excludeId: activeUserId))
            .Should()
            .BeFalse();
        (await repoB.UsernameExistsAsync("ahly_deleted")).Should().BeFalse();
        (await repoB.UsernameExistsAsync("ahly_nonexistent")).Should().BeFalse();
    }

    [Fact]
    public async Task RoleCodeExistsAsync_WithExplicitTenantId_ScopesCorrectlyEvenWhenAmbientTenantDiffers()
    {
        var dbName = $"RoleCodeExplicitTenant_{Guid.NewGuid():N}";
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantARoleId = Guid.NewGuid();
        var deletedRoleId = Guid.NewGuid();
        var platformRoleId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setupCtx.Roles.AddRange(
                new Role
                {
                    Id = tenantARoleId,
                    TenantId = tenantA,
                    Code = "SHARED_COACH",
                    NameEn = "Coach",
                    NameAr = "مدرب",
                    IsActive = true,
                },
                new Role
                {
                    Id = deletedRoleId,
                    TenantId = tenantA,
                    Code = "DELETED_COACH",
                    NameEn = "Deleted Coach",
                    NameAr = "مدرب محذوف",
                    IsActive = false,
                    IsDeleted = true,
                },
                new Role
                {
                    Id = platformRoleId,
                    TenantId = null,
                    Code = "SYSTEM_AUDITOR",
                    NameEn = "System Auditor",
                    NameAr = "مدقق النظام",
                    IsActive = true,
                }
            );
            await setupCtx.SaveChangesAsync();
        }

        // Platform user context (ambient TenantId = null) checking Tenant A and Tenant B explicitly.
        await using var platformCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repo = new RoleRepository(platformCtx);

        (await repo.CodeExistsAsync("SHARED_COACH", tenantA, excludeId: null)).Should().BeTrue();
        (await repo.CodeExistsAsync("SHARED_COACH", tenantA, excludeId: tenantARoleId))
            .Should()
            .BeFalse();
        (await repo.CodeExistsAsync("SHARED_COACH", tenantB, excludeId: null)).Should().BeFalse();
        (await repo.CodeExistsAsync("SHARED_COACH", (Guid?)null, excludeId: null))
            .Should()
            .BeFalse();
        (await repo.CodeExistsAsync("DELETED_COACH", tenantA, excludeId: null)).Should().BeFalse();
        (await repo.CodeExistsAsync("SYSTEM_AUDITOR", (Guid?)null, excludeId: null))
            .Should()
            .BeTrue();
        (await repo.CodeExistsAsync("SYSTEM_AUDITOR", tenantA, excludeId: null)).Should().BeFalse();
    }

    [Fact]
    public async Task CreateRoleCommandHandler_UsesExplicitTenantIdCodeCheck_WhenPlatformUserCreatesTenantRole()
    {
        var targetTenantId = Guid.NewGuid();
        var roles = Substitute.For<IRoleRepository>();
        var users = Substitute.For<IUserRepository>();
        var tenants = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var localizer = Substitute.For<ILocalizer>();

        currentUser.Id.Returns((Guid?)null);
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.HasPermissionForTenant("roles.create", targetTenantId).Returns(true);
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        encryption.TryDecrypt("enc-tenant").Returns(targetTenantId);
        tenants
            .GetByIdAsync(targetTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = targetTenantId,
                    Code = "AHLY",
                    Name = "Al-Ahly",
                }
            );
        roles
            .CodeExistsAsync("AHLY_COACH", targetTenantId, null, Arg.Any<CancellationToken>())
            .Returns(true);
        localizer.AlreadyExists(Arg.Any<string>()).Returns("Role already exists");

        var handler = new CreateRoleCommandHandler(
            roles,
            users,
            tenants,
            encryption,
            unitOfWork,
            quota,
            dataScope,
            currentUser,
            localizer
        );

        var result = await handler.Handle(
            new CreateRoleCommand("Coach", "مدرب", "COACH", null, null, "enc-tenant", 5),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await roles
            .Received(1)
            .CodeExistsAsync("AHLY_COACH", targetTenantId, null, Arg.Any<CancellationToken>());
        await roles
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }
}

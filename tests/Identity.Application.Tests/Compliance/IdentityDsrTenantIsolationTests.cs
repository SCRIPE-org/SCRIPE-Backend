using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Compliance;

/// <summary>
/// Verifies Identity DSR ownership verification, background-job tenant scoping,
/// guest-membership non-ownership, and protected-administrator erasure/restriction blocks.
/// </summary>
public sealed class IdentityDsrTenantIsolationTests
{
    private static SqlServerIdentityDbContext CreateBackgroundDb()
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var backgroundUser = Substitute.For<ICurrentUser>();
        backgroundUser.TenantId.Returns((Guid?)null);
        return new SqlServerIdentityDbContext(options, new DatabaseOptions(), backgroundUser);
    }

    [Fact]
    public async Task OwnershipVerifier_ShouldReturnHomeTenantAndProtectedFlag_IgnoringGuestMembership()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var protectedId = Guid.NewGuid();

        using var db = CreateBackgroundDb();
        db.Users.AddRange(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                TenantId = tenantA,
                Email = "home-a@example.test",
                Username = "home_a",
                PasswordHash = "hash",
                IsProtected = false,
            },
            new global::Identity.Domain.Entities.User
            {
                Id = protectedId,
                TenantId = null,
                Email = "root@scripe.org",
                Username = "root_admin",
                PasswordHash = "hash",
                IsSuperAdmin = true,
                IsProtected = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = tenantB,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var verifier = new IdentityDsrSubjectOwnershipVerifier(db);
        var adminResult = await verifier.VerifySubjectAsync(adminId, SubjectType.Admin);
        var protectedResult = await verifier.VerifySubjectAsync(protectedId, SubjectType.Admin);

        adminResult.Exists.Should().BeTrue();
        adminResult.HomeTenantId.Should().Be(tenantA);
        adminResult.IsProtectedAdmin.Should().BeFalse();

        protectedResult.Exists.Should().BeTrue();
        protectedResult.HomeTenantId.Should().BeNull();
        protectedResult.IsProtectedAdmin.Should().BeTrue();
    }

    [Fact]
    public async Task ExportUserData_InBackgroundScope_ShouldExportHomeTenantAdmin_AndExcludeOtherTenantAndPlatform()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminAId = Guid.NewGuid();
        var platformAdminId = Guid.NewGuid();

        using var db = CreateBackgroundDb();
        var adminA = new global::Identity.Domain.Entities.User
        {
            Id = adminAId,
            TenantId = tenantA,
            FirstName = "Alice",
            LastName = "TenantA",
            Email = "alice@a.test",
            Username = "alice_a",
            PasswordHash = "hash",
        };
        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = platformAdminId,
            TenantId = null,
            FirstName = "Root",
            LastName = "Platform",
            Email = "root@scripe.org",
            Username = "root",
            PasswordHash = "hash",
            IsSuperAdmin = true,
            IsProtected = true,
        };
        db.Users.AddRange(adminA, platformAdmin);
        db.RefreshTokens.AddRange(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = adminAId,
                Token = "tok-a",
                IpAddress = "198.51.100.10",
                ExpiresAt = DateTime.UtcNow.AddDays(7),
            },
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = platformAdminId,
                Token = "tok-root",
                IpAddress = "198.51.100.99",
                ExpiresAt = DateTime.UtcNow.AddDays(7),
            }
        );
        await db.SaveChangesAsync();

        var provider = new IdentityUserDataProvider(
            db,
            NullLogger<IdentityUserDataProvider>.Instance
        );

        // Tenant A exporting its own admin works even when ambient CurrentTenantId is null
        var ownExport = await provider.ExportUserDataAsync(adminAId, SubjectType.Admin, tenantA);
        var ownJson = JsonSerializer.Serialize(ownExport.Data);
        ownJson.Should().Contain("alice@a.test");
        ownJson.Should().Contain("198.51.100.10");

        // Tenant B attempting to export Tenant A admin or Platform Admin receives empty data (no tokens/logins leaked)
        var crossTenantExport = await provider.ExportUserDataAsync(
            adminAId,
            SubjectType.Admin,
            tenantB
        );
        crossTenantExport.Data.Should().BeEmpty();

        var platformProbe = await provider.ExportUserDataAsync(
            platformAdminId,
            SubjectType.Admin,
            tenantA
        );
        platformProbe.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task AnonymizerAndRestrictor_ShouldRefuseProtectedAdmin_EvenInGlobalScope()
    {
        var protectedId = Guid.NewGuid();
        using var db = CreateBackgroundDb();
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = protectedId,
                TenantId = null,
                FirstName = "Root",
                LastName = "Platform",
                Email = "root@scripe.org",
                Username = "root",
                PasswordHash = "hash",
                IsSuperAdmin = true,
                IsProtected = true,
            }
        );
        await db.SaveChangesAsync();

        var anonymizer = new IdentityUserDataAnonymizer(
            db,
            NullLogger<IdentityUserDataAnonymizer>.Instance
        );
        var restrictor = new IdentityUserDataRestrictor(db);

        var anonResult = await anonymizer.AnonymizeUserDataAsync(
            protectedId,
            SubjectType.Admin,
            "ANONYMIZED-test",
            tenantId: null
        );
        var restrictResult = await restrictor.RestrictUserDataAsync(
            protectedId,
            SubjectType.Admin,
            tenantId: null
        );

        anonResult.Success.Should().BeFalse();
        anonResult.Error.Should().Contain("Protected administrators");
        restrictResult.Success.Should().BeFalse();
        restrictResult.Error.Should().Contain("Protected administrators");
    }
}

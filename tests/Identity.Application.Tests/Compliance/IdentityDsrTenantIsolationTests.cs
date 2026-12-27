using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Compliance;

/// <summary>
/// Verifies Identity DSR ownership verification, background-job tenant scoping,
/// guest-membership non-ownership, and protected-operator erasure/restriction blocks.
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

    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("ANONYMIZED-real@example.test", false)]
    [InlineData("ANONYMIZED-real@example.test", true)]
    [InlineData("ANONYMIZED-0123456789abcdef@anonymized.invalid", false)]
    [InlineData("ANONYMIZED-0123456789abcdef@anonymized.invalid", true)]
    public async Task CustomerAccount_Erasure_UsesTenantAndProfileState_NotEmailPresence(
        string? email,
        bool retention
    )
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            Substitute.For<ICurrentUser>()
        );
        await db.Database.EnsureCreatedAsync();

        var home = Guid.NewGuid();
        var other = Guid.NewGuid();
        db.Tenants.AddRange(
            new Tenant
            {
                Id = home,
                Name = "Home",
                Code = "home",
            },
            new Tenant
            {
                Id = other,
                Name = "Other",
                Code = "other",
            }
        );
        var copiedMask = email == "ANONYMIZED-0123456789abcdef@anonymized.invalid";
        var account = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = home,
            Username = "profile",
            PasswordHash = "hash",
            Email = email,
            FirstName = copiedMask ? "ANONYMIZED-0123456789abcdef" : "First",
            LastName = copiedMask ? "ANONYMIZED-0123456789abcdef" : "Last",
            PhoneNumber = copiedMask ? null : "+15550100100",
            IsDeleted = retention,
            DeletedAt = retention ? DateTime.UtcNow.AddDays(-60) : null,
        };
        var user = new global::Identity.Domain.Entities.User
        {
            Id = account.Id,
            TenantId = home,
            Username = "operator",
            PasswordHash = "hash",
            Email = "ANONYMIZED-operator@example.test",
            PhoneNumber = "+15550100101",
        };
        db.Users.Add(user);
        db.CustomerAccounts.Add(account);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = new IdentityUserDataAnonymizer(
            db,
            NullLogger<IdentityUserDataAnonymizer>.Instance
        );
        async Task<int> Run(Guid tenantId)
        {
            if (retention)
            {
                var outcome = await service.EnforceRetentionPolicyAsync(
                    tenantId,
                    RetentionCategoryNames.UserProfile,
                    30,
                    "Anonymize"
                );
                Assert.True(outcome.Handled);
                return outcome.RecordsProcessed;
            }
            var result = await service.AnonymizeUserDataAsync(
                account.Id,
                SubjectType.CustomerAccount,
                "ANONYMIZED-subject",
                tenantId
            );
            Assert.True(result.Success, result.Error);
            return result.FieldsAnonymized;
        }

        Task<CustomerAccount> Read() =>
            db
                .CustomerAccounts.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == account.Id);

        var unknown = await service.AnonymizeUserDataAsync(
            account.Id,
            (SubjectType)999,
            "ANONYMIZED-subject",
            home
        );
        Assert.False(unknown.Success);
        Assert.Contains("subject type", unknown.Error);
        Assert.Equal(0, await Run(other));
        Assert.Equal(account.PhoneNumber, (await Read()).PhoneNumber);
        Assert.Equal(email, (await Read()).Email);
        Assert.Equal(retention ? 1 : 4, await Run(home));
        var erased = await Read();
        Assert.NotEqual(email, erased.Email);
        Assert.StartsWith("ANONYMIZED-", erased.FirstName);
        Assert.Equal(erased.FirstName, erased.LastName);
        Assert.Equal($"{erased.FirstName}@anonymized.invalid", erased.Email);
        Assert.Null(erased.PhoneNumber);
        Assert.Equal(0, await Run(home));
        Assert.Equal(erased.Email, (await Read()).Email);

        var operators = db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == user.Id);
        Assert.Equal(user.Email, (await operators.SingleAsync()).Email);
        Task<AnonymizationResult> EraseOperator() =>
            service.AnonymizeUserDataAsync(user.Id, SubjectType.User, "ANONYMIZED-operator", home);

        var result = await EraseOperator();
        Assert.True(result.Success, result.Error);
        Assert.Equal(4, result.FieldsAnonymized);
        var masked = await operators.SingleAsync();
        Assert.Equal("ANONYMIZED-operator@anonymized.invalid", masked.Email);
        Assert.Null(masked.PhoneNumber);
        Assert.Equal(0, (await EraseOperator()).FieldsAnonymized);
        Assert.Equal(erased.Email, (await Read()).Email);
    }

    [Fact]
    public async Task GlobalErasure_RechecksProtectionForLinkedRecords()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            Substitute.For<ICurrentUser>()
        );
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = id,
                Username = "operator",
                Email = "test@example.test",
                PasswordHash = "hash",
            }
        );
        db.RefreshTokens.Add(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = id,
                Token = "synthetic",
                IpAddress = "198.51.100.10",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
            }
        );
        db.ExternalLogins.Add(
            new ExternalLogin
            {
                Id = Guid.NewGuid(),
                UserId = id,
                ProviderName = "test",
                ProviderKey = "synthetic",
            }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Change protection between the profile write and the two linked mutations.
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER protect_after_profile AFTER UPDATE OF Email ON Users
            BEGIN
                UPDATE Users SET IsProtected = 1 WHERE Id = NEW.Id;
            END;
            """
        );
        var service = new IdentityUserDataAnonymizer(
            db,
            NullLogger<IdentityUserDataAnonymizer>.Instance
        );
        var result = await service.AnonymizeUserDataAsync(
            id,
            SubjectType.User,
            "ANONYMIZED-subject",
            tenantId: null
        );
        Assert.True((await db.Users.IgnoreQueryFilters().SingleAsync()).IsProtected);
        Assert.Null((await db.RefreshTokens.IgnoreQueryFilters().SingleAsync()).RevokedAt);
        Assert.Single(await db.ExternalLogins.IgnoreQueryFilters().ToListAsync());
        Assert.False(result.Success);
    }

    [Fact]
    public async Task OwnershipVerifier_ShouldReturnHomeTenantAndProtectedFlag_IgnoringGuestMembership()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var protectedId = Guid.NewGuid();

        using var db = CreateBackgroundDb();
        db.Users.AddRange(
            new global::Identity.Domain.Entities.User
            {
                Id = userId,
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
                IsSuperUser = true,
                IsProtected = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                MemberTenantId = tenantB,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var verifier = new IdentityDsrSubjectOwnershipVerifier(db);
        var userResult = await verifier.VerifySubjectAsync(userId, SubjectType.User);
        var protectedResult = await verifier.VerifySubjectAsync(protectedId, SubjectType.User);

        userResult.Exists.Should().BeTrue();
        userResult.HomeTenantId.Should().Be(tenantA);
        userResult.IsProtectedUser.Should().BeFalse();

        protectedResult.Exists.Should().BeTrue();
        protectedResult.HomeTenantId.Should().BeNull();
        protectedResult.IsProtectedUser.Should().BeTrue();
    }

    [Fact]
    public async Task ExportUserData_InBackgroundScope_ShouldExportHomeTenantUser_AndExcludeOtherTenantAndPlatform()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userAId = Guid.NewGuid();
        var platformUserId = Guid.NewGuid();

        using var db = CreateBackgroundDb();
        var userA = new global::Identity.Domain.Entities.User
        {
            Id = userAId,
            TenantId = tenantA,
            FirstName = "Alice",
            LastName = "TenantA",
            Email = "alice@a.test",
            Username = "alice_a",
            PasswordHash = "hash",
        };
        var platformUser = new global::Identity.Domain.Entities.User
        {
            Id = platformUserId,
            TenantId = null,
            FirstName = "Root",
            LastName = "Platform",
            Email = "root@scripe.org",
            Username = "root",
            PasswordHash = "hash",
            IsSuperUser = true,
            IsProtected = true,
        };
        db.Users.AddRange(userA, platformUser);
        db.RefreshTokens.AddRange(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = userAId,
                Token = "tok-a",
                IpAddress = "198.51.100.10",
                ExpiresAt = DateTime.UtcNow.AddDays(7),
            },
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = platformUserId,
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

        // Tenant A exporting its own user works even when ambient CurrentTenantId is null
        var ownExport = await provider.ExportUserDataAsync(userAId, SubjectType.User, tenantA);
        var ownJson = JsonSerializer.Serialize(ownExport.Data);
        ownJson.Should().Contain("alice@a.test");
        ownJson.Should().Contain("198.51.100.10");

        // Tenant B attempting to export Tenant A user or Platform User receives empty data (no tokens/logins leaked)
        var crossTenantExport = await provider.ExportUserDataAsync(
            userAId,
            SubjectType.User,
            tenantB
        );
        crossTenantExport.Data.Should().BeEmpty();

        var platformProbe = await provider.ExportUserDataAsync(
            platformUserId,
            SubjectType.User,
            tenantA
        );
        platformProbe.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task AnonymizerAndRestrictor_ShouldRefuseProtectedUser_EvenInGlobalScope()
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
                IsSuperUser = true,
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
            SubjectType.User,
            "ANONYMIZED-test",
            tenantId: null
        );
        var restrictResult = await restrictor.RestrictUserDataAsync(
            protectedId,
            SubjectType.User,
            tenantId: null
        );

        anonResult.Success.Should().BeFalse();
        anonResult.Error.Should().Contain("Protected operators");
        restrictResult.Success.Should().BeFalse();
        restrictResult.Error.Should().Contain("Protected operators");
    }
}

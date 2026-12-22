using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OpenIddict.Abstractions;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests proving <see cref="IdentityDevDataSeeder"/> cleans up orphaned QA/UAT passkeys
/// on seeded development administrators (such as <c>ahly.admin@scripe-dev.local</c>) while preserving
/// personal non-QA passkeys and remaining idempotent across repeated executions.
/// </summary>
public sealed class IdentityDevDataSeederPasskeyCleanupTests
{
    /// <summary>
    /// Verifies that running <see cref="IdentityDevDataSeeder.SeedDevAsync"/> soft-deletes leftover
    /// <c>QA *</c> and <c>UAT *</c> passkeys on <c>ahly.admin@scripe-dev.local</c> so the admin is not
    /// trapped in <c>PasskeyRequired</c>, preserves non-QA passkeys, and is idempotent on repeat runs.
    /// </summary>
    [Fact]
    public async Task SeedDevAsync_SoftDeletesOrphanedQaPasskeysOnAhlyAdmin_WhilePreservingGenuinePasskeysAndRemainingIdempotent()
    {
        var dbName = $"IdentityDevSeedPasskeyCleanup_{Guid.NewGuid():N}";
        var customAhlyAdminId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            var ahlyTenant = new Identity.Domain.Entities.Tenant
            {
                Id = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                Name = "Al Ahly SC",
                HierarchyLevel = 0,
                HierarchyPath = $"/{DevSeedConstants.AhlyTenantId}/",
                IsActive = true,
            };

            var ahlyAdmin = new global::Identity.Domain.Entities.User
            {
                Id = customAhlyAdminId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Username = "ahly.admin",
                Email = "ahly.admin@scripe-dev.local",
                FirstName = "Ahmed",
                LastName = "El-Shenawy",
                PasswordHash = "initial-hash",
                IsActive = true,
                IsSuperAdmin = true,
                IsAccountActivated = true,
            };

            setupCtx.Tenants.Add(ahlyTenant);
            setupCtx.Users.Add(ahlyAdmin);
            setupCtx.AdminPasskeys.AddRange(
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = customAhlyAdminId,
                    CredentialId = "cred_qa_renamed_303307",
                    PublicKey = "cose_key_1",
                    DeviceName = "QA Renamed Key 303307",
                    IsDiscoverable = true,
                },
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = customAhlyAdminId,
                    CredentialId = "cred_qa_platform_366985",
                    PublicKey = "cose_key_2",
                    DeviceName = "QA Platform Key 366985",
                    IsDiscoverable = true,
                },
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = DevSeedConstants.AhlySuperAdminId,
                    CredentialId = "cred_qa_platform_821523",
                    PublicKey = "cose_key_3",
                    DeviceName = "QA Platform Key 821523",
                    IsDiscoverable = true,
                },
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = customAhlyAdminId,
                    CredentialId = "cred_founder_touchid",
                    PublicKey = "cose_key_genuine",
                    DeviceName = "Founder MacBook Touch ID",
                    IsDiscoverable = true,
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

        // Execute twice to verify idempotency and zero duplicate/lock errors.
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var allPasskeys = await verifyCtx.AdminPasskeys.IgnoreQueryFilters().ToListAsync();

        var qaPasskeys = allPasskeys.Where(p => p.DeviceName.StartsWith("QA ")).ToList();
        qaPasskeys.Should().HaveCount(3);
        qaPasskeys.Should().OnlyContain(p => p.IsDeleted && p.DeletedAt.HasValue);

        var genuinePasskey = allPasskeys.Single(p => p.CredentialId == "cred_founder_touchid");
        genuinePasskey.IsDeleted.Should().BeFalse();
        genuinePasskey.DeletedAt.Should().BeNull();
    }

    /// <summary>
    /// Regression test for repeat <c>scripe db seed --dev -m Identity</c> runs: when an
    /// <see cref="OAuthApplication"/> already exists in the DB (including soft-deleted rows) and its
    /// OpenIddict application is synced or missing, re-running seeding must remain idempotent without
    /// duplicating OpenIddict apps or leaving deleted duplicates.
    /// </summary>
    [Fact]
    public async Task SeedDevAsync_OAuthApps_WhenOpenIddictSyncedOrRestored_RemainsIdempotent()
    {
        var dbName = $"IdentityDevSeedOAuth_{Guid.NewGuid():N}";
        var coachAppId = Guid.NewGuid();
        var existingOpenIddictObj = new object();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setupCtx.OAuthApplications.Add(
                new OAuthApplication
                {
                    Id = coachAppId,
                    DisplayName = "SCRIPE Coach Mobile App",
                    ClientId = "scripe-coach-mobile",
                    ClientType = "public",
                    Protocol = "oidc",
                    IsDeleted = true,
                    DeletedAt = DateTime.UtcNow.AddMinutes(-5),
                }
            );
            await setupCtx.SaveChangesAsync();
        }

        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-dev-password");
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");

        var appMgr = Substitute.For<IOpenIddictApplicationManager>();
        var seededClients = new Dictionary<string, (object App, string Id)>(StringComparer.Ordinal)
        {
            ["scripe-coach-mobile"] = (existingOpenIddictObj, coachAppId.ToString()),
        };
        appMgr
            .FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var cid = ci.Arg<string>();
                return new ValueTask<object?>(
                    seededClients.TryGetValue(cid, out var entry) ? entry.App : null
                );
            });
        appMgr
            .CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var desc = ci.Arg<OpenIddictApplicationDescriptor>();
                var obj = new object();
                seededClients[desc.ClientId!] = (obj, Guid.NewGuid().ToString());
                return new ValueTask<object>(obj);
            });
        appMgr
            .GetIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var target = ci.Arg<object>();
                var match = seededClients.Values.FirstOrDefault(v =>
                    ReferenceEquals(v.App, target)
                );
                return new ValueTask<string?>(match.Id);
            });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => IdentityTestDbContextFactory.Create(tenantId: null, dbName));
        services.AddSingleton(passwordHasher);
        services.AddSingleton(idEncryption);
        services.AddSingleton(appMgr);
        await using var serviceProvider = services.BuildServiceProvider();

        var seeder = new IdentityDevDataSeeder();
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var apps = await verifyCtx.OAuthApplications.IgnoreQueryFilters().ToListAsync();
        apps.Where(a => a.ClientId == "scripe-coach-mobile" && !a.IsDeleted)
            .Should()
            .ContainSingle();
        apps.Where(a => a.ClientId == "scripe-athlete-portal" && !a.IsDeleted)
            .Should()
            .ContainSingle();
        apps.Where(a => a.ClientId == "ahly-turnstile-sdk" && !a.IsDeleted)
            .Should()
            .ContainSingle();

        // Coach app already existed in OpenIddict; athlete & turnstile created at most once each.
        await appMgr
            .Received(2)
            .CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>());
    }
}

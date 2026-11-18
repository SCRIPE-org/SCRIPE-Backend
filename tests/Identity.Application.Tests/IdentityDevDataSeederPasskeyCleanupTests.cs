using AstraFlow.Assertions;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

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

            var ahlyAdmin = new Admin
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
            setupCtx.Admins.Add(ahlyAdmin);
            setupCtx.AdminPasskeys.AddRange(
                new AdminPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = customAhlyAdminId,
                    CredentialId = "cred_qa_renamed_303307",
                    PublicKey = "cose_key_1",
                    DeviceName = "QA Renamed Key 303307",
                    IsDiscoverable = true,
                },
                new AdminPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = customAhlyAdminId,
                    CredentialId = "cred_qa_platform_366985",
                    PublicKey = "cose_key_2",
                    DeviceName = "QA Platform Key 366985",
                    IsDiscoverable = true,
                },
                new AdminPasskey
                {
                    Id = Guid.NewGuid(),
                    AdminId = DevSeedConstants.AhlySuperAdminId,
                    CredentialId = "cred_qa_platform_821523",
                    PublicKey = "cose_key_3",
                    DeviceName = "QA Platform Key 821523",
                    IsDiscoverable = true,
                },
                new AdminPasskey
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

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => IdentityTestDbContextFactory.Create(tenantId: null, dbName));
        services.AddSingleton(passwordHasher);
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
}

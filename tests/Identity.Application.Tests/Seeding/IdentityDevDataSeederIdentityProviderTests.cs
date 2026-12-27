using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Identity.Application.Tests.Seeding;

/// <summary>
/// Verifies multi-tenant Identity Provider seeding in <see cref="IdentityDevDataSeeder"/>:
/// global social providers, AHLY OIDC, FALCON custom-mode Entra OIDC, and ACFC inherit-mode SAML 2.0.
/// </summary>
public sealed class IdentityDevDataSeederIdentityProviderTests
{
    [Fact]
    public async Task SeedDevAsync_SeedsExpectedMultiTenantIdPsAndModesIdempotently()
    {
        var dbName = $"IdentityDevSeedIdP_{Guid.NewGuid():N}";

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

        // Execute twice to guarantee idempotency with zero duplicates.
        await seeder.SeedDevAsync(serviceProvider);
        await seeder.SeedDevAsync(serviceProvider);

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);

        var settingsByTenant = await verifyCtx
            .TenantSettings.IgnoreQueryFilters()
            .ToDictionaryAsync(s => s.TenantId, s => s.IdentityProviderMode);

        settingsByTenant[DevSeedConstants.AhlyTenantId].Should().Be("inherit");
        settingsByTenant[DevSeedConstants.CityTenantId].Should().Be("inherit");
        settingsByTenant[DevSeedConstants.FalconTenantId].Should().Be("custom");
        settingsByTenant[DevSeedConstants.ApexTenantId].Should().Be("inherit");
        settingsByTenant[DevSeedConstants.CommunityTenantId].Should().Be("inherit");
        settingsByTenant[DevSeedConstants.ArabContractorsTenantId].Should().Be("inherit");

        var allProviders = await verifyCtx
            .IdentityProviders.IgnoreQueryFilters()
            .Where(ip => !ip.IsDeleted)
            .ToListAsync();

        allProviders.Should().HaveCount(5);

        var falconEntra = allProviders.Single(p => p.Slug == "falcon-entra");
        falconEntra.TenantId.Should().Be(DevSeedConstants.FalconTenantId);
        falconEntra.Name.Should().Be("Desert Falcons Entra ID");
        falconEntra.Protocol.Should().Be("oidc");
        falconEntra.ButtonLabel.Should().Be("Sign in with Falcons SSO");
        falconEntra.ButtonColor.Should().Be("#E5A93C");
        falconEntra.EnabledForOperationalUsers.Should().BeTrue();
        falconEntra.EnabledForCustomerAccounts.Should().BeTrue();
        falconEntra.IsActive.Should().BeTrue();
        falconEntra.ClientSecretEncrypted.Should().Be("enc:dev-falcon-entra-client-secret");

        var acfcSaml = allProviders.Single(p => p.Slug == "acfc-saml");
        acfcSaml.TenantId.Should().Be(DevSeedConstants.ArabContractorsTenantId);
        acfcSaml.Name.Should().Be("Arab Contractors SAML 2.0");
        acfcSaml.Protocol.Should().Be("saml");
        acfcSaml.ButtonLabel.Should().Be("Sign in with ACFC SAML ID");
        acfcSaml.ButtonColor.Should().Be("#FACC15");
        acfcSaml.EnabledForOperationalUsers.Should().BeTrue();
        acfcSaml.EnabledForCustomerAccounts.Should().BeTrue();
        acfcSaml.IsActive.Should().BeTrue();
        acfcSaml.SamlIdpEntityId.Should().NotBeNullOrWhiteSpace();
        acfcSaml.SamlSsoUrl.Should().NotBeNullOrWhiteSpace();
        SamlCertificateHelper
            .TryLoadPublicCertificate(acfcSaml.SamlCertificate, out var cert)
            .Should()
            .BeTrue();
        cert.Should().NotBeNull();
        cert!.Dispose();

        // Verify GetEnabledForOperationalUsersAsync / GetEnabledForCustomerAccountsAsync respect modes & active filters.
        var idpRepo = new IdentityProviderRepository(verifyCtx);

        var falconUsers = await idpRepo.GetEnabledForOperationalUsersAsync(
            DevSeedConstants.FalconTenantId,
            "custom"
        );
        falconUsers.Select(p => p.Slug).Should().BeEquivalentTo(["falcon-entra"]);

        var falconCustomerAccounts = await idpRepo.GetEnabledForCustomerAccountsAsync(
            DevSeedConstants.FalconTenantId,
            "custom"
        );
        falconCustomerAccounts.Select(p => p.Slug).Should().BeEquivalentTo(["falcon-entra"]);

        var acfcUsers = await idpRepo.GetEnabledForOperationalUsersAsync(
            DevSeedConstants.ArabContractorsTenantId,
            "inherit"
        );
        acfcUsers
            .Select(p => p.Slug)
            .Should()
            .BeEquivalentTo(["google", "microsoft", "acfc-saml"]);

        var acfcCustomerAccounts = await idpRepo.GetEnabledForCustomerAccountsAsync(
            DevSeedConstants.ArabContractorsTenantId,
            "inherit"
        );
        acfcCustomerAccounts.Select(p => p.Slug).Should().BeEquivalentTo(["google", "microsoft", "acfc-saml"]);

        var ahlyUsers = await idpRepo.GetEnabledForOperationalUsersAsync(
            DevSeedConstants.AhlyTenantId,
            "inherit"
        );
        ahlyUsers
            .Select(p => p.Slug)
            .Should()
            .BeEquivalentTo(["google", "microsoft", "ahly-okta"]);

        var cityUsers = await idpRepo.GetEnabledForOperationalUsersAsync(
            DevSeedConstants.CityTenantId,
            "inherit"
        );
        cityUsers.Select(p => p.Slug).Should().BeEquivalentTo(["google", "microsoft"]);
    }
}

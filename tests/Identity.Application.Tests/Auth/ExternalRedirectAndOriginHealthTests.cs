using AstraFlow.Assertions;
using Core.Application.Settings;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security and domain health tests for <see cref="TenantDomainRepository"/> and
/// <see cref="ExternalRedirectUriValidator"/> covering verified custom domains,
/// tenant health enforcement, admin domain-management reads, and platform host matching.
/// </summary>
public sealed class ExternalRedirectAndOriginHealthTests
{
    [Fact]
    public async Task ActiveDomainLookupAndValidator_EnforceVerifiedDomainAndHealthyTenant()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var activeTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Active Club",
            Code = "active-club",
        };
        var suspendedTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Suspended Club",
            Code = "suspended-club",
            IsSuspended = true,
        };
        var inactiveTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Inactive Club",
            Code = "inactive-club",
            IsActive = false,
        };
        var deletedTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Deleted Club",
            Code = "deleted-club",
            IsDeleted = true,
        };

        await using (var setup = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setup.Tenants.AddRange(activeTenant, suspendedTenant, inactiveTenant, deletedTenant);
            setup.TenantDomains.AddRange(
                CreateDomain(activeTenant.Id, "portal.club.com", isVerified: true),
                CreateDomain(activeTenant.Id, "pending.club.com", isVerified: false),
                CreateDomain(
                    activeTenant.Id,
                    "deleted-domain.club.com",
                    isVerified: true,
                    isDeleted: true
                ),
                CreateDomain(
                    activeTenant.Id,
                    "disabled-domain.club.com",
                    isVerified: true,
                    isActive: false
                ),
                CreateDomain(suspendedTenant.Id, "suspended.club.com", isVerified: true),
                CreateDomain(inactiveTenant.Id, "inactive.club.com", isVerified: true),
                CreateDomain(deletedTenant.Id, "deleted-tenant.club.com", isVerified: true)
            );
            await setup.SaveChangesAsync();
        }

        await using var readDb = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repository = new TenantDomainRepository(readDb);
        var validator = CreateProductionValidator(repository, "admin.scripe.org");

        (await repository.GetActiveVerifiedByDomainAsync("portal.club.com")).Should().NotBeNull();
        (await validator.IsAllowedAsync("https://portal.club.com/sso/callback")).Should().BeTrue();
        (await validator.IsAllowedAsync("https://PORTAL.CLUB.COM/sso/callback")).Should().BeTrue();

        string[] blockedHosts =
        [
            "pending.club.com",
            "deleted-domain.club.com",
            "disabled-domain.club.com",
            "suspended.club.com",
            "inactive.club.com",
            "deleted-tenant.club.com",
            "unknown.club.com",
        ];

        foreach (var host in blockedHosts)
        {
            (await repository.GetActiveVerifiedByDomainAsync(host)).Should().BeNull();
            (await validator.IsAllowedAsync($"https://{host}/sso/callback")).Should().BeFalse();
        }
    }

    [Fact]
    public async Task AdminManagementAndStatusReads_PreserveUnverifiedAndSuspendedDomains()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var activeTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Admin Managed",
            Code = "managed",
        };
        var suspendedTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Suspended Tenant",
            Code = "suspended-t",
            IsSuspended = true,
        };

        await using (var setup = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            setup.Tenants.AddRange(activeTenant, suspendedTenant);
            setup.TenantDomains.AddRange(
                CreateDomain(activeTenant.Id, "verified.managed.com", isVerified: true),
                CreateDomain(activeTenant.Id, "unverified.managed.com", isVerified: false),
                CreateDomain(suspendedTenant.Id, "portal.suspended.com", isVerified: true)
            );
            await setup.SaveChangesAsync();
        }

        await using var readDb = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var repository = new TenantDomainRepository(readDb);

        var tenantDomains = await repository.GetByTenantIdAsync(activeTenant.Id);
        tenantDomains.Should().HaveCount(2);
        (await repository.DomainExistsAsync("unverified.managed.com")).Should().BeTrue();

        var suspendedBrandingDomain = await repository.GetByDomainAsync("portal.suspended.com");
        suspendedBrandingDomain.Should().NotBeNull();
        suspendedBrandingDomain!.Tenant.IsSuspended.Should().BeTrue();

        (await repository.GetActiveVerifiedByDomainAsync("portal.suspended.com")).Should().BeNull();
    }

    [Fact]
    public async Task IsAllowedAsync_RejectsUnhealthyDomainReturnedByRepository_DefenseInDepth()
    {
        var unhealthyCases = new[]
        {
            CreateDomain(
                Guid.NewGuid(),
                "unverified.example.com",
                isVerified: false,
                tenant: new Tenant { Name = "A", Code = "a" }
            ),
            CreateDomain(
                Guid.NewGuid(),
                "deleted.example.com",
                isVerified: true,
                isDeleted: true,
                tenant: new Tenant { Name = "B", Code = "b" }
            ),
            CreateDomain(
                Guid.NewGuid(),
                "disabled.example.com",
                isVerified: true,
                isActive: false,
                tenant: new Tenant { Name = "C", Code = "c" }
            ),
            CreateDomain(
                Guid.NewGuid(),
                "suspended.example.com",
                isVerified: true,
                tenant: new Tenant
                {
                    Name = "D",
                    Code = "d",
                    IsSuspended = true,
                }
            ),
            CreateDomain(
                Guid.NewGuid(),
                "inactive.example.com",
                isVerified: true,
                tenant: new Tenant
                {
                    Name = "E",
                    Code = "e",
                    IsActive = false,
                }
            ),
            CreateDomain(
                Guid.NewGuid(),
                "deleted-tenant.example.com",
                isVerified: true,
                tenant: new Tenant
                {
                    Name = "F",
                    Code = "f",
                    IsDeleted = true,
                }
            ),
            CreateDomain(Guid.NewGuid(), "orphan.example.com", isVerified: true, tenant: null),
        };

        foreach (var candidate in unhealthyCases)
        {
            var repo = Substitute.For<ITenantDomainRepository>();
            repo.GetActiveVerifiedByDomainAsync(candidate.Domain, Arg.Any<CancellationToken>())
                .Returns(candidate);

            var validator = CreateProductionValidator(repo, "admin.scripe.org");
            (await validator.IsAllowedAsync($"https://{candidate.Domain}/sso/callback"))
                .Should()
                .BeFalse();
        }

        var healthyRepo = Substitute.For<ITenantDomainRepository>();
        healthyRepo
            .GetActiveVerifiedByDomainAsync("portal.example.com", Arg.Any<CancellationToken>())
            .Returns(
                CreateDomain(
                    Guid.NewGuid(),
                    "portal.example.com",
                    isVerified: true,
                    tenant: new Tenant { Name = "Healthy", Code = "healthy" }
                )
            );
        var prodValidator = CreateProductionValidator(healthyRepo, "admin.scripe.org");
        (await prodValidator.IsAllowedAsync("https://portal.example.com:8443/sso/callback"))
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData("admin.scripe.org", "https://auth.scripe.org/sso/callback", true)]
    [InlineData("admin.scripe.org", "https://admin.scripe.org/sso/callback", true)]
    [InlineData("admin.scripe.org", "https://www.scripe.org/sso/callback", true)]
    [InlineData("admin.scripe.org", "https://acme.admin.scripe.org/sso/callback", true)]
    [InlineData("admin.scripe.org", "https://al-ahly.admin.scripe.org/sso/callback", true)]
    [InlineData("scripe.org", "https://auth.scripe.org/sso/callback", true)]
    [InlineData("scripe.org", "https://admin.scripe.org/sso/callback", true)]
    [InlineData("scripe.org", "https://www.scripe.org/sso/callback", true)]
    [InlineData("scripe.org", "https://acme.admin.scripe.org/sso/callback", true)]
    [InlineData("admin.scripe.org", "https://evil.foo.admin.scripe.org/sso/callback", false)]
    [InlineData("scripe.org", "https://evil.foo.admin.scripe.org/sso/callback", false)]
    [InlineData("scripe.org", "https://a.b.c.scripe.org/sso/callback", false)]
    [InlineData("scripe.org", "https://evil.scripe.org/sso/callback", false)]
    [InlineData("admin.scripe.org", "https://evil.scripe.org/sso/callback", false)]
    [InlineData("scripe.org", "https://sub.auth.scripe.org/sso/callback", false)]
    [InlineData("scripe.org", "https://sub.www.scripe.org/sso/callback", false)]
    [InlineData("admin.scripe.org", "https://acme.admin.scripe.org:8443/sso/callback", false)]
    [InlineData("admin.scripe.org", "https://admin.scripe.org.evil.com/sso/callback", false)]
    [InlineData("admin.scripe.org", "http://auth.scripe.org/sso/callback", false)]
    public async Task IsAllowedAsync_RestrictsPlatformDomainWildcardsToAuthorizedHosts(
        string platformDomain,
        string candidateUri,
        bool expectedAllowed
    )
    {
        var validator = CreateProductionValidator(
            Substitute.For<ITenantDomainRepository>(),
            platformDomain,
            corsAllowedOrigins: ["https://*.admin.scripe.org"]
        );

        var actual = await validator.IsAllowedAsync(candidateUri);

        actual.Should().Be(expectedAllowed);
    }

    private static TenantDomain CreateDomain(
        Guid tenantId,
        string domain,
        bool isVerified,
        bool isDeleted = false,
        bool isActive = true,
        Tenant? tenant = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = domain,
            Type = "custom",
            IsVerified = isVerified,
            IsDeleted = isDeleted,
            IsActive = isActive,
            Tenant = tenant!,
        };

    private static ExternalRedirectUriValidator CreateProductionValidator(
        ITenantDomainRepository domainRepository,
        string platformDomain,
        string[]? corsAllowedOrigins = null
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var configValues = new Dictionary<string, string?>();
        if (corsAllowedOrigins is { Length: > 0 })
        {
            for (var i = 0; i < corsAllowedOrigins.Length; i++)
                configValues[$"Cors:AllowedOrigins:{i}"] = corsAllowedOrigins[i];
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();
        var tenancy = Microsoft.Extensions.Options.Options.Create(
            new TenancySettings
            {
                PlatformDomain = platformDomain,
                FrontendBaseUrl = "https://admin.scripe.org",
            }
        );

        return new ExternalRedirectUriValidator(
            tenancy,
            config,
            env,
            domainRepository,
            new HttpContextAccessor()
        );
    }
}

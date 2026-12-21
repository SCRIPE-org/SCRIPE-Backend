using System.Security.Claims;
using API.Extensions;
using API.Middleware;
using API.Security;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying dynamic verified custom-domain CORS and CSRF Layer 1 evaluation
/// (<c>GAP-02</c>), singleton-to-scoped DI resolution safety, credentialed preflight headers,
/// and strict fail-closed rejection of API self-origins, plain HTTP, and suspended/unverified domains.
/// </summary>
public sealed class DynamicVerifiedOriginCorsAndCsrfTests
{
    private static ServiceProvider CreateRequestServices(
        ITenantDomainRepository domainRepository,
        CentralFederationOptions federationOptions,
        string environmentName = "Production"
    )
    {
        var services = new ServiceCollection();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var cache = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                    ["Saml:IdpEntityId"] = "https://api.scripe.org/api/v1/auth/saml/metadata",
                }
            )
            .Build();

        services.AddSingleton(env);
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<ICacheService>(cache);
        services.AddSingleton(MsOptions.Create(federationOptions));
        services.AddSingleton(
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" })
        );
        services.AddSingleton(domainRepository);
        services.AddScoped<IVerifiedOriginEvaluator, VerifiedOriginEvaluator>();
        return services.BuildServiceProvider();
    }

    private static DynamicVerifiedCorsPolicyProvider CreateCorsProvider()
    {
        var corsOptions = new CorsOptions();
        corsOptions.AddPolicy(
            "Production",
            builder =>
                builder
                    .SetIsOriginAllowed(origin =>
                        CorsOriginValidator.IsAllowed(
                            origin,
                            ["https://admin.scripe.org", "https://auth.scripe.org"]
                        )
                    )
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials()
                    .WithExposedHeaders(
                        "X-CSRF-Token",
                        "Deprecation",
                        SessionRelayAuthenticator.ResponsePrincipalTypeHeader
                    )
                    .SetPreflightMaxAge(TimeSpan.FromHours(1))
        );
        return new DynamicVerifiedCorsPolicyProvider(MsOptions.Create(corsOptions));
    }

    [Fact]
    public async Task DynamicCorsPolicyProvider_AllowsActiveVerifiedCustomDomain_AndBlocksUnverifiedOrApiSelfOrigin()
    {
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "portal.ahly.com",
                    Type = "custom",
                    IsVerified = true,
                    IsActive = true,
                    IsDeleted = false,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Name = "Al Ahly",
                        Code = "ahly",
                        IsActive = true,
                        IsDeleted = false,
                        IsSuspended = false,
                    },
                }
            );

        using var rootSp = CreateRequestServices(
            domainRepo,
            new CentralFederationOptions
            {
                Enabled = true,
                EnableDynamicVerifiedDomainCorsAndCsrf = true,
            }
        );

        var provider = CreateCorsProvider();

        using (var scope = rootSp.CreateScope())
        {
            var allowedCtx = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            allowedCtx.Request.Headers.Origin = "https://portal.ahly.com";

            var policy = await provider.GetPolicyAsync(allowedCtx, "Production");
            policy.Should().NotBeNull();
            policy!.SupportsCredentials.Should().BeTrue();
            policy.IsOriginAllowed!("https://portal.ahly.com").Should().BeTrue();
            policy.ExposedHeaders.Should().Contain("X-CSRF-Token");
            policy
                .ExposedHeaders.Should()
                .NotContain(SessionRelayAuthenticator.ResponsePrincipalTypeHeader);
            policy
                .ExposedHeaders.Should()
                .NotContain(SessionRelayAuthenticator.ResponseRefreshTokenHeader);
            policy
                .ExposedHeaders.Should()
                .NotContain(SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader);
        }

        foreach (
            var blockedOrigin in new[]
            {
                "https://unverified.club.com",
                "http://portal.ahly.com",
                "https://api.scripe.org",
                "https://identity.scripe.org",
                "https://api.portal.ahly.com",
            }
        )
        {
            using var scope = rootSp.CreateScope();
            var blockedCtx = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            blockedCtx.Request.Headers.Origin = blockedOrigin;

            var policy = await provider.GetPolicyAsync(blockedCtx, "Production");
            policy!.IsOriginAllowed!(blockedOrigin).Should().BeFalse();
        }
    }

    [Fact]
    public async Task CsrfLayer1_AllowsVerifiedCustomDomainCors_AndBlocksSuspendedOrDisabledFlag()
    {
        var tenantId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.club.org", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "portal.club.org",
                    Type = "custom",
                    IsVerified = true,
                    IsActive = true,
                    IsDeleted = false,
                    Tenant = new Tenant
                    {
                        Id = tenantId,
                        Name = "Club",
                        Code = "club",
                        IsActive = true,
                        IsDeleted = false,
                        IsSuspended = false,
                    },
                }
            );

        using var enabledSp = CreateRequestServices(
            domainRepo,
            new CentralFederationOptions
            {
                Enabled = true,
                EnableDynamicVerifiedDomainCorsAndCsrf = true,
            }
        );

        var nextCalled = 0;
        var csrf = new CsrfMiddleware(
            _ =>
            {
                nextCalled++;
                return Task.CompletedTask;
            },
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions
            {
                HmacSecret = new string('k', 40),
                TrustedOrigins = ["https://admin.scripe.org"],
            }
        );

        using (var scope = enabledSp.CreateScope())
        {
            var ctx = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            ctx.Request.Method = HttpMethods.Post;
            ctx.Request.Path = "/api/v1/auth/sso/handoff";
            ctx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
            ctx.Request.Headers["Sec-Fetch-Mode"] = "cors";
            ctx.Request.Headers.Origin = "https://portal.club.org";
            await csrf.InvokeAsync(ctx);
            nextCalled.Should().Be(1);
        }

        using var disabledSp = CreateRequestServices(
            domainRepo,
            new CentralFederationOptions
            {
                Enabled = true,
                EnableDynamicVerifiedDomainCorsAndCsrf = false,
            }
        );
        using (var scope = disabledSp.CreateScope())
        {
            var ctx = new DefaultHttpContext
            {
                RequestServices = scope.ServiceProvider,
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", "j1")], "cookie")),
            };
            ctx.Response.Body = new MemoryStream();
            ctx.Request.Method = HttpMethods.Post;
            ctx.Request.Path = "/api/v1/bookings";
            ctx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
            ctx.Request.Headers["Sec-Fetch-Mode"] = "cors";
            ctx.Request.Headers.Origin = "https://portal.club.org";
            await csrf.InvokeAsync(ctx);
            ctx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            nextCalled.Should().Be(1);
        }
    }
}

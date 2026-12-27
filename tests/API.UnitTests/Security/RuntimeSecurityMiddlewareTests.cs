using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using API.Controllers;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Authentication;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Host/API middleware, scheme handler, authorization, and controller-attribute tests for Wave 1 &amp; Wave 4.
/// </summary>
public sealed class RuntimeSecurityMiddlewareTests
{
    [Fact]
    public async Task PatAuthentication_And_PermissionAuthorization_ShouldDenySystemProtectedBypassForScopedPat()
    {
        var userId = Guid.NewGuid();
        var patId = Guid.NewGuid();

        var authenticator = Substitute.For<IPersonalAccessTokenAuthenticator>();
        authenticator
            .AuthenticateAsync("scr_pat_valid", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(
                new PersonalAccessTokenValidationResult(
                    IsValid: true,
                    UserId: userId,
                    PatId: patId,
                    Username: "superadmin",
                    TenantId: null,
                    EffectivePermissions: ["analytics.read"]
                )
            );

        var services = new ServiceCollection();
        services.AddSingleton(authenticator);
        var sp = services.BuildServiceProvider();

        var optionsMonitor = Substitute.For<IOptionsMonitor<AuthenticationSchemeOptions>>();
        optionsMonitor
            .Get(PersonalAccessTokenDefaults.AuthenticationScheme)
            .Returns(new AuthenticationSchemeOptions());
        var handler = new PersonalAccessTokenAuthenticationHandler(
            optionsMonitor,
            NullLoggerFactory.Instance,
            UrlEncoder.Default
        );

        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Request.Headers.Authorization = "Bearer scr_pat_valid";
        await handler.InitializeAsync(
            new AuthenticationScheme(
                PersonalAccessTokenDefaults.AuthenticationScheme,
                null,
                typeof(PersonalAccessTokenAuthenticationHandler)
            ),
            ctx
        );
        var auth = await handler.AuthenticateAsync();
        auth.Succeeded.Should().BeTrue();
        ctx.User = auth.Principal!;

        // PermissionCache says userId IS SystemProtectedUser and holds all permissions
        var permCache = Substitute.For<IUserPermissionCache>();
        permCache
            .GetIsSystemProtectedUserAsync(userId, Arg.Any<CancellationToken>())
            .Returns(true);
        permCache
            .TryGetCachedIsSystemProtectedUser(userId, out Arg.Any<bool>())
            .Returns(call =>
            {
                call[1] = true;
                return true;
            });
        permCache
            .GetPermissionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    ["analytics.read", "tenants.delete"],
                    StringComparer.OrdinalIgnoreCase
                )
            );
        permCache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>()).Returns([]);

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(ctx);
        var currentUser = new CurrentUserService(
            accessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            permCache
        );
        currentUser.IsSystemProtectedUser.Should().BeFalse();
        currentUser.HasPermission("analytics.read").Should().BeTrue();
        currentUser.HasPermission("tenants.delete").Should().BeFalse();

        var authHandler = new PermissionAuthorizationHandler(permCache);

        var allowedReq = new PermissionRequiredAttribute("analytics.read");
        var allowedCtx = new AuthorizationHandlerContext([allowedReq], ctx.User, null);
        await ((IAuthorizationHandler)authHandler).HandleAsync(allowedCtx);
        allowedCtx.HasSucceeded.Should().BeTrue();

        var deniedReq = new PermissionRequiredAttribute("tenants.delete");
        var deniedCtx = new AuthorizationHandlerContext([deniedReq], ctx.User, null);
        await ((IAuthorizationHandler)authHandler).HandleAsync(deniedCtx);
        deniedCtx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task TrustedCidrEnforcementMiddleware_ShouldBlockUntrustedIpAcrossAnyModule_AndSkipApiKeys()
    {
        var userId = Guid.NewGuid();
        var evaluator = Substitute.For<IUserCidrAllowlistEvaluator>();
        evaluator
            .EvaluateAsync(userId, "198.51.100.42", Arg.Any<CancellationToken>())
            .Returns(
                (false, "Client IP '198.51.100.42' is not within the configured CIDR allowlist.")
            );

        var nextCalled = false;
        var mw = new TrustedCidrEnforcementMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<TrustedCidrEnforcementMiddleware>.Instance
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IpAddress.Returns("198.51.100.42");

        var blockedCtx = new DefaultHttpContext();
        blockedCtx.Request.Path = "/api/v1/venue/courts";
        blockedCtx.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );
        await mw.InvokeAsync(blockedCtx, evaluator, currentUser);
        blockedCtx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        nextCalled.Should().BeFalse();

        var apiKeyCtx = new DefaultHttpContext();
        apiKeyCtx.Request.Path = "/api/v1/venue/courts";
        apiKeyCtx.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim("operational_user", "true"),
                    new Claim("apiKey", "true"),
                ],
                "ApiKeyAuthentication"
            )
        );
        await mw.InvokeAsync(apiKeyCtx, evaluator, currentUser);
        nextCalled.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(AccountPrincipalTypes.User)]
    [InlineData(AccountPrincipalTypes.CustomerAccount)]
    public async Task ApiKeyUsageMiddleware_ShouldFindTenantKeyIgnoringAmbientFilter_AndCsrfShouldAllowApiKeyAuth(
        string? ambientFamily
    )
    {
        var tenantId = Guid.NewGuid();
        var rawKey = "scr_live_test_api_key_12345";
        var keyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey)));

        var dbOptions = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var ambientNullUser = Substitute.For<ICurrentUser>();
        ambientNullUser.TenantId.Returns((Guid?)null);

        var keyId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        ambientNullUser.Id.Returns((Guid?)creatorId);
        await using var db = new SqlServerIntegrationsDbContext(
            dbOptions,
            new DatabaseOptions(),
            ambientNullUser
        );
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                CreatedBy = creatorId,
                Name = "Tenant Key",
                KeyHash = keyHash,
                Prefix = "scr_live",
                Scopes = "analytics.read, venue.view",
            }
        );
        await db.SaveChangesAsync();

        var permCache = Substitute.For<IUserPermissionCache>();
        await using var services = new ServiceCollection()
            .AddSingleton<IntegrationsDbContext>(db)
            .AddSingleton(Substitute.For<ICacheService>())
            .AddSingleton(permCache)
            .BuildServiceProvider();

        permCache
            .GetPermissionsAsync(creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "analytics.read",
                    "venue.view",
                    "billing.manage",
                }
            );
        permCache
            .GetRolesAsync(creatorId, Arg.Any<CancellationToken>())
            .Returns(["TENANT_ANALYST"]);
        permCache
            .GetRestrictedFieldsAsync(creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["venue"] = ["internalMargin"],
                }
            );
        permCache
            .GetPermissionScopesAsync(creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["venue.view"] = "own_tenant",
                }
            );
        permCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var csrf = new CsrfMiddleware(
            _ => Task.CompletedTask,
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions { HmacSecret = new string('k', 40) }
        );

        var apiMw = new ApiKeyUsageMiddleware(ctx => csrf.InvokeAsync(ctx), services);

        var httpCtx = new DefaultHttpContext();
        httpCtx.Request.Method = HttpMethods.Post;
        httpCtx.Request.Path = "/api/v1/analytics/export";
        httpCtx.Request.Headers["X-API-Key"] = rawKey;
        httpCtx.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");

        // The host authenticates the session before running API-key middleware.
        if (ambientFamily is not null)
        {
            httpCtx.User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(AccountPrincipalTypes.ClaimName, ambientFamily),
                        new Claim(
                            "operational_user",
                            ambientFamily == AccountPrincipalTypes.User ? "true" : "false"
                        ),
                        new Claim("tenantId", Guid.NewGuid().ToString()),
                    ],
                    "Cookies"
                )
            );
            AccountPrincipalTypes.TryReadSessionPrincipal(httpCtx.User, out _).Should().BeTrue();
        }

        httpCtx.RequestServices = services;
        await apiMw.InvokeAsync(httpCtx);
        httpCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpCtx.User.Identity?.IsAuthenticated.Should().BeTrue();
        httpCtx.User.FindFirst("tenantId")?.Value.Should().Be(tenantId.ToString());
        httpCtx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value.Should().Be(keyId.ToString());
        httpCtx.User.FindFirst("auth_method")?.Value.Should().Be("api_key");
        httpCtx.User.HasClaim(c => c.Type == AccountPrincipalTypes.ClaimName).Should().BeFalse();
        AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(httpCtx.User).Should().BeTrue();
        AccountPrincipalTypes.TryReadSessionPrincipal(httpCtx.User, out _).Should().BeFalse();
        permCache
            .Received(1)
            .PrimeCache(
                keyId,
                Arg.Is<IReadOnlyList<string>>(r => r.Count == 1 && r[0] == "TENANT_ANALYST"),
                Arg.Is<IReadOnlyList<string>>(s =>
                    s.Count == 2 && s[0] == "analytics.read" && s[1] == "venue.view"
                ),
                Arg.Is<IReadOnlyDictionary<string, List<string>>?>(rf =>
                    rf != null && rf.ContainsKey("venue") && rf["venue"].Contains("internalMargin")
                ),
                Arg.Is<IReadOnlyDictionary<string, string>?>(ps =>
                    ps != null && ps.ContainsKey("venue.view") && ps["venue.view"] == "own_tenant"
                ),
                false
            );
    }

    [Fact]
    public async Task PlatformTenantIdentityProvidersController_ShouldBePlatformUserOnly_AndRejectInvalidTenant()
    {
        var type = typeof(PlatformTenantIdentityProvidersController);
        type.IsSealed.Should().BeTrue();
        type.GetCustomAttributes(typeof(PlatformUserOnlyAttribute), inherit: false)
            .Should()
            .NotBeEmpty();

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("bad-tenant-id").Returns((Guid?)null);

        var controller = new PlatformTenantIdentityProvidersController(
            Substitute.For<ISender>(),
            enc
        );
        var res = await controller.GetAll("bad-tenant-id");
        res.Should().BeOfType<Microsoft.AspNetCore.Mvc.NotFoundResult>();
    }
}

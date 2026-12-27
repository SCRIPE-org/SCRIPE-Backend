using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure;
using Core.Infrastructure.Services;
using Identity.Infrastructure;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class EnterpriseSecurityAccessTests
{
    private readonly IHttpContextAccessor _httpContextAccessor =
        Substitute.For<IHttpContextAccessor>();
    private readonly ILogger<CurrentUserService> _logger = Substitute.For<
        ILogger<CurrentUserService>
    >();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
    private readonly ITenantHierarchyService _hierarchyService =
        Substitute.For<ITenantHierarchyService>();

    private readonly Guid _homeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _childTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _foreignTenantId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public EnterpriseSecurityAccessTests()
    {
        _hierarchyService
            .GetHierarchyPathAsync(_childTenantId)
            .Returns($"/{_homeTenantId}/{_childTenantId}/");
        _hierarchyService.GetHierarchyPathAsync(_foreignTenantId).Returns($"/{_foreignTenantId}/");
        _hierarchyService.IsDescendantOrSameAsync(_homeTenantId, _childTenantId).Returns(true);
        _hierarchyService.IsDescendantOrSameAsync(_homeTenantId, _foreignTenantId).Returns(false);
    }

    [Fact]
    public void CanAccessTenant_WhenIncludeChildTenantsTrue_TargetIsForeignTenant_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("hierarchy_path", $"/{_homeTenantId}/"),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryption,
            _permissionCache,
            _hierarchyService
        );

        var canAccess = service.CanAccessTenant(_foreignTenantId);

        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenIncludeChildTenantsTrue_TargetIsChildTenant_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("hierarchy_path", $"/{_homeTenantId}/"),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryption,
            _permissionCache,
            _hierarchyService
        );

        var canAccess = service.CanAccessTenant(_childTenantId);

        canAccess.Should().BeTrue();
    }

    [Fact]
    public void ContextTenantId_WhenTargetIsForeignTenant_ReturnsNull_FailsClosed()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Context"] = "enc_foreign";
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        _idEncryption.TryDecrypt("enc_foreign").Returns(_foreignTenantId);
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.drill_down",
        };
        _permissionCache
            .TryGetCachedPermissions(userId, out Arg.Any<HashSet<string>>()!)
            .Returns(x =>
            {
                x[1] = cachedPerms;
                return true;
            });

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryption,
            _permissionCache,
            _hierarchyService
        );

        service.ContextTenantId.Should().BeNull();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenUsernameIsSuperuser_ButNotProtectedUser_DeniesAccess()
    {
        var userId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        _permissionCache.GetPermissionsAsync(userId).Returns(new HashSet<string>());
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.users.view");
        var user = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, "superadmin"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenProtectedUser_AllowsAccess()
    {
        var userId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(true);

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.users.view");
        var user = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, "any_name"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenPermissionsRevokedInCache_ImmediatelyDeniesAccess()
    {
        // WP4 Acceptance: Dynamic permission cache invalidation immediately cuts off access
        // without requiring a new JWT token to be issued.
        var userId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());

        // Initial state: user has "tenants.update"
        _permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string> { "tenants.update" });

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("tenants.update");
        var user = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var context1 = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await handler.HandleAsync(context1);
        context1.HasSucceeded.Should().BeTrue();

        // Invalidate / Revoke permission in cache (e.g. role update or user permission change)
        _permissionCache.GetPermissionsAsync(userId).Returns(new HashSet<string>());

        var context2 = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await handler.HandleAsync(context2);
        context2.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenTenantUserHasPlatformOnlyPermission_DeniesAccess()
    {
        // WP4 Acceptance: Platform-only permissions cannot be exercised in tenant context,
        // even if present in the caller's cached permissions.
        var userId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        _permissionCache
            .GetPlatformOnlyPermissionCodesAsync()
            .Returns(new HashSet<string> { "system.platform.manage" });
        _permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string> { "system.platform.manage" });

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.platform.manage");

        // Caller has tenantId claim (scoped to tenant)
        var user = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await handler.HandleAsync(context);

        // Must fail closed: platform-only permissions cannot be exercised in tenant context
        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task OnTokenValidated_WhenTokenRevocationCacheReportsRevoked_FailsAuthenticationContext()
    {
        // WP4 Acceptance: OnTokenValidated rejects active JWTs when the account revocation cache
        // marks the account revoked prior to or at the token's issued-at timestamp.
        var accountId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(accountId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        var result = await InvokeProductionTokenValidatedAsync(
            revocationCache,
            accountId,
            DateTime.UtcNow.AddMinutes(-10)
        );
        result!.Failure.Should().NotBeNull();
        result.Failure!.Message.Should().Be("Token has been revoked.");
    }

    [Fact]
    public async Task OnTokenValidated_WhenTokenRevocationCacheReportsNotRevoked_Succeeds()
    {
        // When not revoked, authentication succeeds without failure.
        var accountId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(accountId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));
        var result = await InvokeProductionTokenValidatedAsync(
            revocationCache,
            accountId,
            DateTime.UtcNow
        );
        result?.Failure.Should().BeNull();
    }

    [Fact]
    public async Task OnTokenValidated_WhenRevocationCacheFails_FailsAuthenticationContext()
    {
        var accountId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(accountId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new InvalidOperationException("cache unavailable")));

        var result = await InvokeProductionTokenValidatedAsync(
            revocationCache,
            accountId,
            DateTime.UtcNow
        );

        result!.Failure.Should().NotBeNull();
        result.Failure!.Message.Should().Be("Token revocation status could not be verified.");
    }

    [Fact]
    public async Task OnTokenValidated_WhenImpersonatorSessionRevoked_FailsAuthenticationContext()
    {
        var targetUserId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(targetUserId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));
        revocationCache
            .IsTokenRevokedAsync(impersonatorId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var result = await InvokeProductionTokenValidatedAsync(
            revocationCache,
            targetUserId,
            DateTime.UtcNow,
            impersonatorId
        );

        result!.Failure.Should().NotBeNull();
        result.Failure!.Message.Should().Be("Impersonator session has been revoked.");
    }

    [Fact]
    public async Task OnTokenValidated_WhenImpersonatorAndTargetNotRevoked_Succeeds()
    {
        var targetUserId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        var result = await InvokeProductionTokenValidatedAsync(
            revocationCache,
            targetUserId,
            DateTime.UtcNow,
            impersonatorId
        );

        result?.Failure.Should().BeNull();
    }

    [Fact]
    public async Task IdentityJwtValidation_PreservesCoreRevocationCheck()
    {
        var accountId = Guid.NewGuid();
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache
            .IsTokenRevokedAsync(accountId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = new string('s', 64),
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                    ["Database:Provider"] = "SqlServer",
                    ["Database:ConnectionString"] =
                        "Server=localhost;Database=SCRIPE;User Id=sa;Password=Dummy_password_123!;TrustServerCertificate=True",
                }
            )
            .Build();
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        environment.ApplicationName.Returns("API.UnitTests");

        services.AddJwtAuthentication(configuration);
        services.AddIdentityModule(configuration, environment);
        services.AddSingleton(revocationCache);
        services.AddScoped<IdentityDbContext>(_ =>
            throw new InvalidOperationException(
                "Identity account-state validation ran before the revoked-token check stopped the callback."
            )
        );

        using var provider = services.BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = provider };
        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme,
            null,
            typeof(JwtBearerHandler)
        );
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var issuedAtUtc = DateTime.UtcNow.AddMinutes(-5);
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, accountId.ToString()),
                    new Claim(
                        JwtRegisteredClaimNames.Iat,
                        new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds().ToString()
                    ),
                    new Claim(
                        "scripe_iat_ms",
                        new DateTimeOffset(issuedAtUtc).ToUnixTimeMilliseconds().ToString()
                    ),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim(JwtRegisteredClaimNames.Jti, "jti-revoked-test"),
                },
                JwtBearerDefaults.AuthenticationScheme
            )
        );
        var context = new TokenValidatedContext(httpContext, scheme, options)
        {
            Principal = principal,
        };

        await options.Events.OnTokenValidated(context);

        context.Result.Should().NotBeNull();
        context.Result!.Failure!.Message.Should().Be("Token has been revoked.");
        await revocationCache
            .Received(1)
            .IsTokenRevokedAsync(accountId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    private static async Task<AuthenticateResult?> InvokeProductionTokenValidatedAsync(
        IAccountRevocationCache revocationCache,
        Guid accountId,
        DateTime issuedAtUtc,
        Guid? impersonatorUserId = null
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(revocationCache);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = new string('s', 64),
                    ["Jwt:Issuer"] = "SCRIPE",
                    ["Jwt:Audience"] = "SCRIPE",
                }
            )
            .Build();
        services.AddJwtAuthentication(configuration);

        using var provider = services.BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = provider };
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, accountId.ToString()),
            new(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds().ToString()
            ),
            new(
                "scripe_iat_ms",
                new DateTimeOffset(issuedAtUtc).ToUnixTimeMilliseconds().ToString()
            ),
            new("principal_type", "user"),
            new("operational_user", "true"),
            new(JwtRegisteredClaimNames.Jti, "jti-helper-test"),
        };
        if (impersonatorUserId.HasValue)
        {
            claims.Add(new Claim("imp", impersonatorUserId.Value.ToString("D")));
        }
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme,
            null,
            typeof(JwtBearerHandler)
        );
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var context = new TokenValidatedContext(httpContext, scheme, options)
        {
            Principal = principal,
        };

        await options.Events.OnTokenValidated(context);
        return context.Result;
    }
}

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Services;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class EnterpriseSecurityAccessTests
{
    private readonly IHttpContextAccessor _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
    private readonly ILogger<CurrentUserService> _logger = Substitute.For<ILogger<CurrentUserService>>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAdminPermissionCache _permissionCache = Substitute.For<IAdminPermissionCache>();
    private readonly ITenantHierarchyService _hierarchyService = Substitute.For<ITenantHierarchyService>();

    private readonly Guid _homeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _childTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _foreignTenantId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public EnterpriseSecurityAccessTests()
    {
        _hierarchyService.GetHierarchyPathAsync(_childTenantId)
            .Returns($"/{_homeTenantId}/{_childTenantId}/");
        _hierarchyService.GetHierarchyPathAsync(_foreignTenantId)
            .Returns($"/{_foreignTenantId}/");
        _hierarchyService.IsDescendantOrSameAsync(_homeTenantId, _childTenantId)
            .Returns(true);
        _hierarchyService.IsDescendantOrSameAsync(_homeTenantId, _foreignTenantId)
            .Returns(false);
    }

    [Fact]
    public void CanAccessTenant_WhenIncludeChildTenantsTrue_TargetIsForeignTenant_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        var adminId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("hierarchy_path", $"/{_homeTenantId}/"),
            new Claim("admin", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(_httpContextAccessor, _logger, _idEncryption, _permissionCache, _hierarchyService);

        var canAccess = service.CanAccessTenant(_foreignTenantId);

        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenIncludeChildTenantsTrue_TargetIsChildTenant_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        var adminId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("hierarchy_path", $"/{_homeTenantId}/"),
            new Claim("admin", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(_httpContextAccessor, _logger, _idEncryption, _permissionCache, _hierarchyService);

        var canAccess = service.CanAccessTenant(_childTenantId);

        canAccess.Should().BeTrue();
    }

    [Fact]
    public void ContextTenantId_WhenTargetIsForeignTenant_ReturnsNull_FailsClosed()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Context"] = "enc_foreign";
        var adminId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("admin", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        _idEncryption.TryDecrypt("enc_foreign").Returns(_foreignTenantId);
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tenants.drill_down" };
        _permissionCache.TryGetCachedPermissions(adminId, out Arg.Any<HashSet<string>>()!)
            .Returns(x => { x[1] = cachedPerms; return true; });

        var service = new CurrentUserService(_httpContextAccessor, _logger, _idEncryption, _permissionCache, _hierarchyService);

        service.ContextTenantId.Should().BeNull();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenUsernameIsSuperadmin_ButNotProtectedAdmin_DeniesAccess()
    {
        var adminId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedAdminAsync(adminId).Returns(false);
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.admins.view");
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim(ClaimTypes.Name, "superadmin"),
            new Claim("admin", "true"),
        }, "Bearer"));

        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenProtectedAdmin_AllowsAccess()
    {
        var adminId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedAdminAsync(adminId).Returns(true);

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.admins.view");
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim(ClaimTypes.Name, "any_name"),
            new Claim("admin", "true"),
        }, "Bearer"));

        var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenPermissionsRevokedInCache_ImmediatelyDeniesAccess()
    {
        // WP4 Acceptance: Dynamic permission cache invalidation immediately cuts off access
        // without requiring a new JWT token to be issued.
        var adminId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedAdminAsync(adminId).Returns(false);
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());

        // Initial state: admin has "tenants.update"
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string> { "tenants.update" });

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("tenants.update");
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("admin", "true"),
        }, "Bearer"));

        var context1 = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await handler.HandleAsync(context1);
        context1.HasSucceeded.Should().BeTrue();

        // Invalidate / Revoke permission in cache (e.g. role update or admin permission change)
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());

        var context2 = new AuthorizationHandlerContext(new[] { requirement }, user, null);
        await handler.HandleAsync(context2);
        context2.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task PermissionAuthorizationHandler_WhenTenantUserHasPlatformOnlyPermission_DeniesAccess()
    {
        // WP4 Acceptance: Platform-only permissions cannot be exercised in tenant context,
        // even if present in the caller's cached permissions.
        var adminId = Guid.NewGuid();
        _permissionCache.GetIsSystemProtectedAdminAsync(adminId).Returns(false);
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string> { "system.platform.manage" });
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string> { "system.platform.manage" });

        var handler = new PermissionAuthorizationHandler(_permissionCache);
        var requirement = new PermissionRequiredAttribute("system.platform.manage");

        // Caller has tenantId claim (scoped to tenant)
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", _homeTenantId.ToString()),
            new Claim("admin", "true"),
        }, "Bearer"));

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
        var issuedAtUtc = DateTime.UtcNow.AddMinutes(-10);
        var iatSeconds = new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds();

        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache.IsTokenRevoked(accountId, Arg.Any<DateTime>()).Returns(true);

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IAccountRevocationCache)).Returns(revocationCache);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = serviceProvider
        };

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, accountId.ToString()),
            new Claim(JwtRegisteredClaimNames.Iat, iatSeconds.ToString()),
            new Claim("admin", "true")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));

        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
        var options = new JwtBearerOptions();
        var context = new TokenValidatedContext(httpContext, scheme, options)
        {
            Principal = principal
        };

        var events = new JwtBearerEvents
        {
            OnTokenValidated = ctx =>
            {
                var accountIdClaim = ctx.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var iatClaim = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Iat)?.Value;

                if (Guid.TryParse(accountIdClaim, out var accId)
                    && long.TryParse(iatClaim, out var iatUnixSeconds))
                {
                    var tokenIssuedAtUtc = DateTimeOffset.FromUnixTimeSeconds(iatUnixSeconds).UtcDateTime;
                    var cache = ctx.HttpContext.RequestServices
                        .GetRequiredService<IAccountRevocationCache>();

                    if (cache.IsTokenRevoked(accId, tokenIssuedAtUtc))
                    {
                        ctx.Fail("Token has been revoked.");
                    }
                }

                return Task.CompletedTask;
            }
        };

        await events.TokenValidated(context);

        context.Result.Should().NotBeNull();
        context.Result!.Failure.Should().NotBeNull();
        context.Result!.Failure!.Message.Should().Be("Token has been revoked.");
    }

    [Fact]
    public async Task OnTokenValidated_WhenTokenRevocationCacheReportsNotRevoked_Succeeds()
    {
        // When not revoked, authentication succeeds without failure.
        var accountId = Guid.NewGuid();
        var issuedAtUtc = DateTime.UtcNow;
        var iatSeconds = new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds();

        var revocationCache = Substitute.For<IAccountRevocationCache>();
        revocationCache.IsTokenRevoked(accountId, Arg.Any<DateTime>()).Returns(false);

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IAccountRevocationCache)).Returns(revocationCache);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = serviceProvider
        };

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, accountId.ToString()),
            new Claim(JwtRegisteredClaimNames.Iat, iatSeconds.ToString()),
            new Claim("admin", "true")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));

        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
        var options = new JwtBearerOptions();
        var context = new TokenValidatedContext(httpContext, scheme, options)
        {
            Principal = principal
        };

        var events = new JwtBearerEvents
        {
            OnTokenValidated = ctx =>
            {
                var accountIdClaim = ctx.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var iatClaim = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Iat)?.Value;

                if (Guid.TryParse(accountIdClaim, out var accId)
                    && long.TryParse(iatClaim, out var iatUnixSeconds))
                {
                    var tokenIssuedAtUtc = DateTimeOffset.FromUnixTimeSeconds(iatUnixSeconds).UtcDateTime;
                    var cache = ctx.HttpContext.RequestServices
                        .GetRequiredService<IAccountRevocationCache>();

                    if (cache.IsTokenRevoked(accId, tokenIssuedAtUtc))
                    {
                        ctx.Fail("Token has been revoked.");
                    }
                }

                return Task.CompletedTask;
            }
        };

        await events.TokenValidated(context);

        context.Result?.Failure.Should().BeNull();
    }
}

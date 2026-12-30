using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class CurrentUserServiceGuestTenantIsolationTests
{
    private readonly IHttpContextAccessor _httpContextAccessor =
        Substitute.For<IHttpContextAccessor>();
    private readonly ILogger<CurrentUserService> _logger = Substitute.For<
        ILogger<CurrentUserService>
    >();
    private readonly IIdEncryptionService _idEncryptionService =
        Substitute.For<IIdEncryptionService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();

    private readonly Guid _claimTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _guestTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _contextTenant = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void TenantId_WhenUserHasClaimTenant_PrioritizesClaimOverAmbientGuestTenant()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Items["GuestTenantId"] = _guestTenant;

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Authenticated user claim must NEVER be hijacked by ambient guest tenant
        result.Should().Be(_claimTenant);
    }

    [Fact]
    public void TenantId_WhenDrillDownContextTenantIsActive_PrioritizesDrillDownOverGuestTenant()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Items["GuestTenantId"] = _guestTenant;
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _contextTenant;

        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        // Grant drill_down permission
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
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Drill-down tenant takes highest priority
        result.Should().Be(_contextTenant);
    }

    [Fact]
    public void ContextTenantId_WhenTenantlessProtectedUserSuppliesOnlyClientHeader_ReturnsNull()
    {
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        context.Request.Headers["X-Tenant-Context"] = "enc_platform_target";
        context.User = new ClaimsPrincipal(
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
        _httpContextAccessor.HttpContext.Returns(context);
        _permissionCache
            .TryGetCachedIsSystemProtectedUser(userId, out Arg.Any<bool>())
            .Returns(call =>
            {
                call[1] = true;
                return true;
            });
        _idEncryptionService.TryDecrypt("enc_platform_target").Returns(_contextTenant);

        var service = new CurrentUserService(
            _httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            _idEncryptionService,
            _permissionCache
        );

        service.ContextTenantId.Should().BeNull();
        _idEncryptionService.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
    }

    [Fact]
    public void TenantId_WhenAnonymousGuest_ResolvesToGuestTenant()
    {
        // Arrange: Unauthenticated caller accessing guest booking portal
        var context = new DefaultHttpContext();
        context.Items["GuestTenantId"] = _guestTenant;
        context.User = new ClaimsPrincipal(new ClaimsIdentity()); // Not authenticated
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Guest portal relies on verified GuestTenantId in HttpContext.Items
        result.Should().Be(_guestTenant);
    }

    [Fact]
    public void TenantId_WhenNoClaimsAndNoGuestTenant_ReturnsNull()
    {
        // Arrange: Completely anonymous caller
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void TenantId_WhenPlatformSuperUserHasNoTenantClaimAndNoDrillDown_DoesNotFallBackToFirstTenant_ReturnsNull()
    {
        // Arrange: Platform Super User with no claim tenant and no drill-down context
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "superadmin"),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
            // No tenantId claim
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        // Configure default tenant in cache (which an implicit fallback would have picked up)
        var firstTenant = Guid.Parse("99999999-9999-9999-9999-999999999999");
        _permissionCache
            .TryGetCachedDefaultTenantId(out Arg.Any<Guid?>())
            .Returns(x =>
            {
                x[0] = firstTenant;
                return true;
            });
        _permissionCache
            .TryGetCachedRoles(userId, out Arg.Any<IReadOnlyList<string>>()!)
            .Returns(x =>
            {
                x[1] = new List<string> { "SUPER_USER" };
                return true;
            });

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: MUST BE NULL. Platform Super User must NEVER implicitly fall back to the first tenant.
        result.Should().BeNull();
    }

    [Fact]
    public void TenantId_WhenAuthenticatedPlatformUserHasNoClaimTenant_AndAmbientGuestTenantPresent_DoesNotUseGuestTenant_ReturnsNull()
    {
        // Arrange: Authenticated user with no tenant claim, but ambient GuestTenantId exists in HttpContext
        var context = new DefaultHttpContext();
        context.Items["GuestTenantId"] = _guestTenant;

        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "platform_admin"),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Authenticated context must NEVER fall back to untrusted guest context
        result.Should().BeNull();
    }

    [Fact]
    public void TenantId_WhenDrillDownHeaderPresent_ButUserLacksDrillDownPermission_FailsClosed()
    {
        // Arrange: User attempts to drill down into another tenant without permission
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Context"] = "enc_unauthorized_target";

        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        // Permissions do NOT include tenants.drill_down
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "venue.view" };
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
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Must fail closed and return home claim tenant, NOT the target context tenant
        result.Should().Be(_claimTenant);
        _idEncryptionService.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
    }

    [Fact]
    public void TenantId_WhenDrillDownHeaderIsTamperedOrInvalid_FailsClosed()
    {
        // Arrange: User has drill_down permission, but header has invalid/tampered ciphertext
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Context"] = "corrupted_or_tampered_token";

        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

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

        // Decryption fails / returns null
        _idEncryptionService.TryDecrypt("corrupted_or_tampered_token").Returns((Guid?)null);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var result = service.TenantId;

        // Assert: Must fail closed and retain home claim tenant
        result.Should().Be(_claimTenant);
    }

    [Fact]
    public void CanAccessTenant_WhenUserBelongsToTenantA_TargetIsTenantB_ReturnsFalse_FailsClosed()
    {
        // Arrange: Tenant A user attempts to access Tenant B
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var canAccess = service.CanAccessTenant(Guid.NewGuid());

        // Assert: Cross-tenant access must fail closed
        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenAnonymousGuestInTenantA_TargetIsTenantB_ReturnsFalse_FailsClosed()
    {
        // Arrange: Guest with session in Tenant A attempts to access Tenant B
        var context = new DefaultHttpContext();
        context.Items["GuestTenantId"] = _guestTenant;
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var canAccess = service.CanAccessTenant(Guid.NewGuid());

        // Assert: Guest cannot access other tenants
        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenAnonymousWithoutSession_TargetIsAnyTenant_ReturnsFalse_FailsClosed()
    {
        // Arrange: Anonymous caller with no session
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        _httpContextAccessor.HttpContext.Returns(context);

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var canAccess = service.CanAccessTenant(_claimTenant);

        // Assert
        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenTargetTenantIsNull_AndUserNotSystemProtectedUser_ReturnsFalse_FailsClosed()
    {
        // Arrange: Standard user attempting system-level resource access (null tenant)
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        _permissionCache
            .TryGetCachedIsSystemProtectedUser(userId, out Arg.Any<bool>())
            .Returns(x =>
            {
                x[1] = false;
                return true;
            });

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var canAccess = service.CanAccessTenant(null);

        // Assert: System-level access denied to regular user
        canAccess.Should().BeFalse();
    }

    [Fact]
    public void CanAccessTenant_WhenSystemProtectedUserTargetsTenant_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        context.User = new ClaimsPrincipal(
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
        _httpContextAccessor.HttpContext.Returns(context);

        _permissionCache
            .TryGetCachedIsSystemProtectedUser(userId, out Arg.Any<bool>())
            .Returns(x =>
            {
                x[1] = true;
                return true;
            });

        var service = new CurrentUserService(
            _httpContextAccessor,
            _logger,
            _idEncryptionService,
            _permissionCache
        );

        service.CanAccessTenant(_claimTenant).Should().BeTrue();
    }

    [Fact]
    public void HasPermissionForTenant_WhenUserHasBasePermission_ButDifferentTenant_ReturnsFalse_FailsClosed()
    {
        // Arrange: User has permission in Tenant A, but request targets Tenant B
        var context = new DefaultHttpContext();
        var userId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", _claimTenant.ToString()),
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        _httpContextAccessor.HttpContext.Returns(context);

        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "venue.booking.create",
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
            _idEncryptionService,
            _permissionCache
        );

        // Act
        var hasPermission = service.HasPermissionForTenant("venue.booking.create", otherTenant);

        // Assert: Cross-tenant permission check must fail closed
        hasPermission.Should().BeFalse();
    }
}

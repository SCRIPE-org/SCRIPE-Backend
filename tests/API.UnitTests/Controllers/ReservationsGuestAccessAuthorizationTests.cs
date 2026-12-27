using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Regression tests verifying permission attributes and runtime authorization outcomes for
/// guest-access management endpoints on <see cref="ReservationsController"/>.
/// </summary>
public sealed class ReservationsGuestAccessAuthorizationTests
{
    [Fact]
    public void GuestAccessEndpoints_DeclareExpectedPermissionsAndRoutes()
    {
        var generateMethod = typeof(ReservationsController).GetMethod(
            nameof(ReservationsController.GenerateGuestAccess)
        )!;
        var sendMethod = typeof(ReservationsController).GetMethod(
            nameof(ReservationsController.SendGuestLink)
        )!;
        var statusMethod = typeof(ReservationsController).GetMethod(
            nameof(ReservationsController.GetGuestAccessStatus)
        )!;
        var revokeMethod = typeof(ReservationsController).GetMethod(
            nameof(ReservationsController.RevokeGuestAccess)
        )!;

        generateMethod
            .GetCustomAttribute<HttpPostAttribute>()!
            .Template.Should()
            .Be("{id}/guest-access");
        sendMethod
            .GetCustomAttribute<HttpPostAttribute>()!
            .Template.Should()
            .Be("{id}/send-guest-link");
        statusMethod
            .GetCustomAttribute<HttpGetAttribute>()!
            .Template.Should()
            .Be("{id}/guest-access");
        revokeMethod
            .GetCustomAttribute<HttpDeleteAttribute>()!
            .Template.Should()
            .Be("{id}/guest-access");

        GetPermissionRequirement(generateMethod).Permission.Should().Be("reservations.update");
        GetPermissionRequirement(sendMethod).Permission.Should().Be("reservations.update");
        GetPermissionRequirement(statusMethod).Permission.Should().Be("reservations.view");
        GetPermissionRequirement(revokeMethod).Permission.Should().Be("reservations.cancel");
    }

    [Fact]
    public async Task ReservationsViewOnlyCaller_IsDeniedMutatingGuestAccessEndpoints_AndAllowedStatusRead()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());
        permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string>(["reservations.view"]));

        var handler = new PermissionAuthorizationHandler(permissionCache);
        var caller = BuildTenantUser(userId, tenantId);

        var generateCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.GenerateGuestAccess))],
            caller,
            null
        );
        var sendCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.SendGuestLink))],
            caller,
            null
        );
        var statusCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.GetGuestAccessStatus))],
            caller,
            null
        );
        var revokeCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.RevokeGuestAccess))],
            caller,
            null
        );

        await handler.HandleAsync(generateCtx);
        await handler.HandleAsync(sendCtx);
        await handler.HandleAsync(statusCtx);
        await handler.HandleAsync(revokeCtx);

        generateCtx.HasSucceeded.Should().BeFalse();
        sendCtx.HasSucceeded.Should().BeFalse();
        statusCtx.HasSucceeded.Should().BeTrue();
        revokeCtx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task ReservationsUpdateCaller_IsAllowedGenerateAndSend_AndDeniedRevoke()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache.GetIsSystemProtectedUserAsync(userId).Returns(false);
        permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());
        permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string>(["reservations.update"]));

        var handler = new PermissionAuthorizationHandler(permissionCache);
        var caller = BuildTenantUser(userId, tenantId);

        var generateCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.GenerateGuestAccess))],
            caller,
            null
        );
        var sendCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.SendGuestLink))],
            caller,
            null
        );
        var revokeCtx = new AuthorizationHandlerContext(
            [GetPermissionRequirement(nameof(ReservationsController.RevokeGuestAccess))],
            caller,
            null
        );

        await handler.HandleAsync(generateCtx);
        await handler.HandleAsync(sendCtx);
        await handler.HandleAsync(revokeCtx);

        generateCtx.HasSucceeded.Should().BeTrue();
        sendCtx.HasSucceeded.Should().BeTrue();
        revokeCtx.HasSucceeded.Should().BeFalse();
    }

    private static PermissionRequiredAttribute GetPermissionRequirement(string methodName) =>
        GetPermissionRequirement(typeof(ReservationsController).GetMethod(methodName)!);

    private static PermissionRequiredAttribute GetPermissionRequirement(MethodInfo method) =>
        method.GetCustomAttribute<PermissionRequiredAttribute>()
        ?? throw new InvalidOperationException(
            $"Method {method.Name} is missing PermissionRequiredAttribute."
        );

    private static ClaimsPrincipal BuildTenantUser(Guid userId, Guid tenantId) =>
        new(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim("tenantId", tenantId.ToString()),
                ],
                "Bearer"
            )
        );
}

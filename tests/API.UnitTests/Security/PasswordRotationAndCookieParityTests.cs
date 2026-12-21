using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying controller + cookie/middleware parity for Pair B:
/// <see cref="AdminsController.ChangePassword"/> rotated <see cref="TokenResponse"/> (<c>HIGH-07</c>),
/// <see cref="CookieAuthMiddleware"/> interception across admin/user password-rotation routes,
/// <see cref="CustomerAccountAuthController"/> parity endpoints, and <c>Confirm2FA</c> <c>refreshRequired</c> signaling.
/// </summary>
public sealed class PasswordRotationAndCookieParityTests
{
    [Fact]
    public async Task AdminsController_ChangePassword_ShouldReturn200TokenResponse_WithCookieRefreshTokenFallback()
    {
        var sender = Substitute.For<ISender>();
        ChangeAdminPasswordCommand? captured = null;
        sender
            .Send(
                Arg.Do<ChangeAdminPasswordCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new TokenResponse(
                        "new-jwt",
                        "new-rt",
                        DateTime.UtcNow.AddMinutes(30),
                        StaySignedIn: true
                    )
                )
            );

        var controller = new AdminsController(
            sender,
            Substitute.For<IStreamSender>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>()
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request = { Headers = { ["X-Refresh-Token"] = "header-rt" } },
                },
            },
        };

        var result = await controller.ChangePassword(
            "enc-id",
            new ChangePasswordRequest("Old!1", "New!2", "123456")
        );

        var ok = Assert.IsType<OkObjectResult>(result);
        var tokenResponse = Assert.IsType<TokenResponse>(ok.Value);
        tokenResponse.AccessToken.Should().Be("new-jwt");
        captured.Should().NotBeNull();
        captured!.RefreshToken.Should().Be("header-rt");
    }

    [Theory]
    [InlineData("/api/v1/admins/enc-123/change-password")]
    [InlineData("/api/v1/auth/customer-account/change-password")]
    [InlineData("/api/v1/auth/customer-account/force-change-password")]
    public async Task CookieAuthMiddleware_ShouldInjectCookieAndRotateHttpOnlyCookie_OnPasswordRotationRoutes(
        string routePath
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);
        string? observedRequestBody = null;

        var mw = new CookieAuthMiddleware(
            async ctx =>
            {
                observedRequestBody = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    JsonSerializer.Serialize(
                        new
                        {
                            accessToken = "rot-jwt",
                            refreshToken = "rot-rt",
                            staySignedIn = true,
                        }
                    ),
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Microsoft.Extensions.Options.Options.Create(new CookieAuthOptions()),
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings())
        );

        var http = new DefaultHttpContext();
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = routePath;
        http.Request.ContentType = "application/json";
        http.Request.Headers.Cookie = "scripe_refresh_token=existing-cookie-rt";
        http.Request.Body = new MemoryStream(
            Encoding.UTF8.GetBytes("{\"newPassword\":\"Strong!9\"}")
        );
        http.Response.Body = new MemoryStream();

        await mw.InvokeAsync(http);

        observedRequestBody.Should().Contain("existing-cookie-rt");
        var setCookie = http.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scripe_refresh_token=rot-rt");
        setCookie.Should().Contain("httponly");

        http.Response.Body.Position = 0;
        using var doc = JsonDocument.Parse(http.Response.Body);
        doc.RootElement.TryGetProperty("refreshToken", out _).Should().BeFalse();
        doc.RootElement.GetProperty("accessToken").GetString().Should().Be("rot-jwt");
    }

    [Fact]
    public async Task CustomerAccountAuthController_And_AdminAuthController_ShouldExposeLogoutChangeAndConfirmRefreshParity()
    {
        var logoutMethod = typeof(CustomerAccountAuthController).GetMethod(
            nameof(CustomerAccountAuthController.Logout)
        )!;
        logoutMethod.GetCustomAttribute<AllowAnonymousAttribute>().Should().NotBeNull();
        logoutMethod
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("token-refresh");

        var userId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<ConfirmCustomerAccount2FACommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        mediator
            .Send(Arg.Any<Confirm2FACommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        mediator
            .Send(
                Arg.Any<ForceCustomerAccountChangePasswordCommand>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new TokenResponse(
                        "u-jwt",
                        "u-rt",
                        DateTime.UtcNow.AddMinutes(30),
                        RequireMfaEnrollment: true
                    )
                )
            );

        var claims = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test")
        );
        var userCtrl = new CustomerAccountAuthController(mediator)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = claims },
            },
        };

        var userConfirm = Assert.IsType<OkObjectResult>(
            await userCtrl.Confirm2FA(new Confirm2FARequest("123456"))
        );
        JsonSerializer.Serialize(userConfirm.Value).Should().Contain("\"refreshRequired\":true");

        var userForce = Assert.IsType<OkObjectResult>(
            await userCtrl.ForceChangePassword(
                new ForceChangePasswordRequest("NewPass!9", "NewPass!9")
            )
        );
        Assert.IsType<TokenResponse>(userForce.Value).RequireMfaEnrollment.Should().BeTrue();

        var adminCtrl = new AdminAuthController(mediator)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = claims },
            },
        };
        var adminConfirm = Assert.IsType<OkObjectResult>(
            await adminCtrl.Confirm2FA(new Confirm2FARequest("123456"))
        );
        JsonSerializer.Serialize(adminConfirm.Value).Should().Contain("\"refreshRequired\":true");
    }

    [Theory]
    [InlineData("/api/v1/auth/customer-account/change-password")]
    [InlineData("/api/v1/auth/customer-account/force-change-password")]
    [InlineData("/api/v1/admins/enc-1/change-password")]
    public async Task MustChangePasswordMiddleware_ShouldPermitUserAndAdminPasswordRotationPaths(
        string path
    )
    {
        var nextCalled = false;
        var mw = new MustChangePasswordMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var http = new DefaultHttpContext
        {
            Request = { Method = HttpMethods.Post, Path = path },
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("mcp", "true")], "Test")),
        };

        await mw.InvokeAsync(http);
        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task CustomerAccountAuthController_And_AdminsController_ShouldUseConfiguredBrandingCookieNames()
    {
        var sender = Substitute.For<ISender>();
        RevokeRefreshTokenCommand? revoked = null;
        ChangeCustomerAccountPasswordCommand? userChange = null;
        ChangeAdminPasswordCommand? adminChange = null;
        sender
            .Send(Arg.Do<RevokeRefreshTokenCommand>(c => revoked = c), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        sender
            .Send(
                Arg.Do<ChangeCustomerAccountPasswordCommand>(c => userChange = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(new TokenResponse("u-jwt", "u-rt", DateTime.UtcNow.AddMinutes(30)))
            );
        sender
            .Send(
                Arg.Do<ChangeAdminPasswordCommand>(c => adminChange = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(new TokenResponse("a-jwt", "a-rt", DateTime.UtcNow.AddMinutes(30)))
            );

        var branding = Microsoft.Extensions.Options.Options.Create(
            new BrandingSettings { CookiePrefix = "scripe" }
        );
        var userCtrl = new CustomerAccountAuthController(sender, branding)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request = { Headers = { Cookie = "scripe_refresh_token=custom-user-rt" } },
                },
            },
        };

        var logoutResult = await userCtrl.Logout();
        Assert.IsType<NoContentResult>(logoutResult);
        revoked!.RefreshToken.Should().Be("custom-user-rt");
        var cleared = userCtrl.HttpContext.Response.Headers.SetCookie.ToString();
        cleared.Should().Contain("scripe_refresh_token=;");
        cleared.Should().Contain("scripe.oidc.session=;");

        await userCtrl.ChangePassword(
            new CustomerAccountChangePasswordRequest("Old!1", "New!2", "New!2")
        );
        userChange!.RefreshToken.Should().Be("custom-user-rt");

        var adminsCtrl = new AdminsController(
            sender,
            Substitute.For<IStreamSender>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            branding
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request = { Headers = { Cookie = "scripe_refresh_token=custom-admin-rt" } },
                },
            },
        };

        await adminsCtrl.ChangePassword("enc-id", new ChangePasswordRequest("Old!1", "New!2"));
        adminChange!.RefreshToken.Should().Be("custom-admin-rt");
    }

    [Fact]
    public async Task UserLogoutScope_And_MembershipModeMfaWall_ShouldRespectCentralFederationAndTargetPolicy()
    {
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<RevokeRefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var branding = Microsoft.Extensions.Options.Options.Create(
            new BrandingSettings { CookiePrefix = "scripe" }
        );
        var fedOpts = Microsoft.Extensions.Options.Options.Create(
            new global::Identity.Application.Options.CentralFederationOptions { Enabled = true }
        );

        var appLogoutCtx = new DefaultHttpContext
        {
            Request = { Headers = { Cookie = "scripe_refresh_token=rt-app" } },
        };
        var userCtrl = new CustomerAccountAuthController(sender, branding, fedOpts)
        {
            ControllerContext = new ControllerContext { HttpContext = appLogoutCtx },
        };
        await userCtrl.Logout(new LogoutRequest("rt-app", "app"));
        var appCookies = appLogoutCtx.Response.Headers.SetCookie.ToString();
        appCookies.Should().Contain("scripe_refresh_token=;");
        appCookies.Should().NotContain("scripe.oidc.session=;");

        var centralLogoutCtx = new DefaultHttpContext
        {
            Request = { QueryString = new QueryString("?logoutScope=central") },
        };
        userCtrl.ControllerContext = new ControllerContext { HttpContext = centralLogoutCtx };
        await userCtrl.Logout(null);
        centralLogoutCtx
            .Response.Headers.SetCookie.ToString()
            .Should()
            .Contain("scripe.oidc.session=;");

        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var policySvc =
            Substitute.For<global::Identity.Application.Abstractions.ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(targetTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Application.Abstractions.EffectiveSecurityPolicyDto(
                    targetTenantId,
                    new(8, 128, false, false, false, false, null, 0, false),
                    new(5, 15),
                    new(Require2FA: true),
                    new(30, 7, 60, null),
                    new(10, 10, 3, 15, 5, 60)
                )
            );
        var adminRepo = Substitute.For<global::Identity.Domain.Interfaces.IAdminRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.Admin
                {
                    Id = adminId,
                    IsActive = true,
                    IsAccountActivated = true,
                    IsTwoFactorEnabled = false,
                }
            );

        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSingleton(policySvc);
        services.AddSingleton(adminRepo);
        using var sp = services.BuildServiceProvider();

        var mfaMw = new RequireMfaEnrollmentMiddleware(_ => Task.CompletedTask);
        var switchedHttp = new DefaultHttpContext
        {
            RequestServices = sp,
            Request = { Method = HttpMethods.Get, Path = "/api/v1/crm/leads" },
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, adminId.ToString())],
                    "Test"
                )
            ),
        };
        switchedHttp.Items[
            Core.Application.Constants.TenantContextRequestItemKeys.ValidatedContextMode
        ] = Core.Application.Constants.TenantContextRequestItemKeys.MembershipMode;
        switchedHttp.Items[
            Core.Application.Constants.TenantContextRequestItemKeys.ValidatedTenantId
        ] = targetTenantId;
        switchedHttp.Response.Body = new MemoryStream();

        await mfaMw.InvokeAsync(switchedHttp);
        switchedHttp.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }
}

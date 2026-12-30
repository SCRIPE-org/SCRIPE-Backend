using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Regression tests verifying <c>VETO-9</c> Bearer logout revocation: authenticated matching
/// principals always blacklist their active <c>jti</c> (and lock Sudo for operational users)
/// even when an unknown, stale, or cross-principal refresh token is also supplied.
/// </summary>
public sealed class BearerLogoutRevocationSecurityTests
{
    private static ClaimsPrincipal BuildPrincipal(
        Guid id,
        string principalType,
        string userFlag,
        string jti
    ) =>
        new(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, id.ToString("D")),
                    new Claim(AccountPrincipalTypes.ClaimName, principalType),
                    new Claim("operational_user", userFlag),
                    new Claim(JwtRegisteredClaimNames.Jti, jti),
                ],
                "Bearer"
            )
        );

    [Fact]
    public async Task UserLogout_WithActiveBearerAndStaleRefreshToken_StillRevokesJtiAndLocksSudo()
    {
        var userId = Guid.NewGuid();
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<RevokeRefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var jwtService = Substitute.For<IJwtService>();
        jwtService.ExpiryMinutes.Returns(30);
        var sudoService = Substitute.For<ISudoService>();

        var services = new ServiceCollection()
            .AddSingleton(revocationCache)
            .AddSingleton(jwtService)
            .AddSingleton(sudoService)
            .BuildServiceProvider();
        await using var _ = services;

        var ctrl = new UserAuthController(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions())
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    User = BuildPrincipal(userId, AccountPrincipalTypes.User, "true", "jti-op-1"),
                },
            },
        };

        await ctrl.Logout(new LogoutRequest("stale-unknown-rt"));

        await sender
            .Received(1)
            .Send(
                Arg.Is<RevokeRefreshTokenCommand>(c => c.RefreshToken == "stale-unknown-rt"),
                Arg.Any<CancellationToken>()
            );
        await revocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "jti-op-1",
                TimeSpan.FromMinutes(30),
                Arg.Any<CancellationToken>()
            );
        await sudoService
            .Received(1)
            .LockSessionAsync(userId, "jti-op-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CustomerLogout_WithActiveBearerAndStaleRefreshToken_StillRevokesJti()
    {
        var customerId = Guid.NewGuid();
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<RevokeRefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var jwtService = Substitute.For<IJwtService>();
        jwtService.ExpiryMinutes.Returns(45);

        var services = new ServiceCollection()
            .AddSingleton(revocationCache)
            .AddSingleton(jwtService)
            .BuildServiceProvider();
        await using var _ = services;

        var ctrl = new CustomerAccountAuthController(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions())
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    User = BuildPrincipal(
                        customerId,
                        AccountPrincipalTypes.CustomerAccount,
                        "false",
                        "jti-cust-1"
                    ),
                },
            },
        };

        await ctrl.Logout(new LogoutRequest("stale-unknown-rt"));

        await sender
            .Received(1)
            .Send(
                Arg.Is<RevokeRefreshTokenCommand>(c => c.RefreshToken == "stale-unknown-rt"),
                Arg.Any<CancellationToken>()
            );
        await revocationCache
            .Received(1)
            .MarkJtiRevokedAsync(
                "jti-cust-1",
                TimeSpan.FromMinutes(45),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CrossPrincipalBearerLogout_DoesNotRevokeMismatchedPrincipalJtiOrSudo()
    {
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<RevokeRefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));
        var revocationCache = Substitute.For<IAccountRevocationCache>();
        var sudoService = Substitute.For<ISudoService>();
        var services = new ServiceCollection()
            .AddSingleton(revocationCache)
            .AddSingleton(sudoService)
            .BuildServiceProvider();
        await using var _ = services;

        var userCtrl = new UserAuthController(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions())
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    User = BuildPrincipal(
                        Guid.NewGuid(),
                        AccountPrincipalTypes.CustomerAccount,
                        "false",
                        "jti-wrong-1"
                    ),
                },
            },
        };
        await userCtrl.Logout(new LogoutRequest("stale-unknown-rt"));

        var customerCtrl = new CustomerAccountAuthController(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions())
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    User = BuildPrincipal(
                        Guid.NewGuid(),
                        AccountPrincipalTypes.User,
                        "true",
                        "jti-wrong-2"
                    ),
                },
            },
        };
        await customerCtrl.Logout(new LogoutRequest("stale-unknown-rt"));

        await revocationCache
            .DidNotReceive()
            .MarkJtiRevokedAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
        await sudoService
            .DidNotReceive()
            .LockSessionAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}

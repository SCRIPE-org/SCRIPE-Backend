using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.Passkey;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies HttpOnly session-bound <c>scripe_sudo_token</c> cookie issuance and eviction across
/// <see cref="SudoController"/> and <see cref="PasskeyController"/>.
/// </summary>
public sealed class SudoControllerCookieTests
{
    [Fact]
    public async Task SudoController_Verify_SetsHttpOnlyLaxApiCookie_AndLockClearsIt()
    {
        var mediator = Substitute.For<ISender>();
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        mediator
            .Send(Arg.Any<VerifySudoCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<SudoVerifyResponseDto>.Success(
                    new SudoVerifyResponseDto(
                        IsActive: true,
                        SudoToken: "v1.payload.sig",
                        ExpiresAtUtc: expiresAtUtc,
                        MethodUsed: "password",
                        ExpiresInSeconds: 900,
                        MandatoryFactorPolicy: "StandardPasswordOrMfa"
                    )
                )
            );
        mediator
            .Send(Arg.Any<LockSudoCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<SudoLockResponseDto>.Success(new SudoLockResponseDto(true, DateTime.UtcNow))
            );

        var httpContext = new DefaultHttpContext();
        var controller = new SudoController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var verifyResult = await controller.Verify(
            new VerifySudoRequest("password", Password: "secret"),
            CancellationToken.None
        );

        verifyResult.Should().BeOfType<OkObjectResult>();
        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scripe_sudo_token=v1.payload.sig");
        setCookie.Should().Contain("path=/api");
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=lax");

        var lockContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = lockContext };
        var lockResult = await controller.Lock(CancellationToken.None);

        lockResult.Should().BeOfType<OkObjectResult>();
        var deleteCookie = lockContext.Response.Headers.SetCookie.ToString();
        deleteCookie.Should().Contain("scripe_sudo_token=");
        deleteCookie.Should().Contain("path=/api");
        deleteCookie.Should().Contain("expires=Thu, 01 Jan 1970");
    }

    [Fact]
    public async Task PasskeyController_SudoVerify_SetsHttpOnlyLaxApiCookie_WhenSucceeded()
    {
        var mediator = Substitute.For<ISender>();
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(15);
        mediator
            .Send(Arg.Any<BiometricSudoVerifyCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<SudoVerifyResult>.Success(
                    new SudoVerifyResult(
                        SudoToken: "v1.passkey.sig",
                        ExpiresAt: expiresAtUtc,
                        Verified: true,
                        ExpiresInSeconds: 900,
                        MethodUsed: "passkey",
                        MandatoryFactorPolicy: "PasskeyRequired"
                    )
                )
            );

        var httpContext = new DefaultHttpContext();
        var controller = new PasskeyController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await controller.SudoVerify(
            new BiometricSudoVerifyRequest(
                "cred",
                "authData",
                "clientData",
                "sig",
                null,
                "challenge-token"
            ),
            CancellationToken.None
        );

        result.Should().BeOfType<OkObjectResult>();
        var setCookie = httpContext.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scripe_sudo_token=v1.passkey.sig");
        setCookie.Should().Contain("path=/api");
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=lax");
    }
}

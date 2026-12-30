using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.GetOidcIdentity;
using Identity.Application.Queries.OAuthApplication;
using Identity.Application.Queries.ValidateOidcClientCredentials;
using Identity.Application.Queries.ValidateOidcTokenPrincipal;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace API.UnitTests.Security;

/// <summary>
/// Controller-level security tests covering SEC-03 (OIDC consent Deny via OpenIddict Forbid),
/// SEC-04 (OIDC <c>/connect/token</c> live principal and <c>client_credentials</c> checks),
/// and SEC-11 (rate limiting policies &amp; uniform responses on user verification endpoints).
/// </summary>
public sealed class OidcServerAndUserVerificationSecurityTests
{
    [Fact]
    public async Task Authorize_PostWithDecisionDeny_ShouldReturnOpenIddictAccessDeniedForbid()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var dataProtection = new EphemeralDataProtectionProvider();
        var protector = dataProtection.CreateProtector("OidcConsent.Ticket");
        var consentTicket = protector.Protect(
            $"{userId}|partner-app|openid profile|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"
        );

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetOidcIdentityQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OidcIdentityDto(userId, "user1", true, tenantId)));
        mediator
            .Send(Arg.Any<GetOAuthApplicationByClientIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OAuthApplication
                    {
                        Id = Guid.NewGuid(),
                        ClientId = "partner-app",
                        DisplayName = "Partner App",
                        TenantId = tenantId,
                        RequireConsent = true,
                        IsActive = true,
                    }
                )
            );

        var sessionPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, "user1"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim("tenantId", tenantId.ToString()),
                ],
                "OidcSession"
            )
        );

        var controller = CreateOidcServerController(
            mediator,
            dataProtection,
            new OpenIddictRequest
            {
                ClientId = "partner-app",
                Scope = "openid profile",
                RedirectUri = "https://partner.example.com/callback",
                ResponseType = OpenIddictConstants.ResponseTypes.Code,
            },
            authScheme: "OidcSession",
            authenticatedPrincipal: sessionPrincipal,
            method: HttpMethods.Post,
            formValues: new Dictionary<string, StringValues>
            {
                ["consent_ticket"] = consentTicket,
                ["decision"] = "deny",
            },
            cookieHeader: "scr_refresh_token=rt-valid"
        );

        var actionResult = await controller.Authorize();

        var forbid = actionResult.Should().BeOfTypeAndWhich<ForbidResult>().Subject;
        forbid
            .AuthenticationSchemes.Should()
            .Contain(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        forbid.Properties.Should().NotBeNull();
        forbid
            .Properties!.Items[OpenIddictServerAspNetCoreConstants.Properties.Error]
            .Should()
            .Be(OpenIddictConstants.Errors.AccessDenied);
    }

    [Fact]
    public async Task Authorize_PostWithInvalidConsentTicket_ShouldForbidOidcSession()
    {
        var userId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetOidcIdentityQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OidcIdentityDto(userId, "user1", false, null)));
        mediator
            .Send(Arg.Any<GetOAuthApplicationByClientIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OAuthApplication
                    {
                        Id = Guid.NewGuid(),
                        ClientId = "partner-app",
                        DisplayName = "Partner App",
                        RequireConsent = true,
                        IsActive = true,
                    }
                )
            );

        var sessionPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("principal_type", "customer_account"),
                    new Claim("operational_user", "false"),
                ],
                "OidcSession"
            )
        );

        var controller = CreateOidcServerController(
            mediator,
            new EphemeralDataProtectionProvider(),
            new OpenIddictRequest { ClientId = "partner-app", Scope = "openid" },
            authScheme: "OidcSession",
            authenticatedPrincipal: sessionPrincipal,
            method: HttpMethods.Post,
            formValues: new Dictionary<string, StringValues>
            {
                ["consent_ticket"] = "tampered-ticket",
                ["decision"] = "deny",
            },
            cookieHeader: "scr_refresh_token=rt-valid"
        );

        var actionResult = await controller.Authorize();

        var forbid = actionResult.Should().BeOfTypeAndWhich<ForbidResult>().Subject;
        forbid.AuthenticationSchemes.Should().Contain("OidcSession");
    }

    [Fact]
    public async Task Exchange_RefreshOrCode_ShouldReturnInvalidGrant_WhenPrincipalCheckFails()
    {
        var subjectId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Is<ValidateOidcTokenPrincipalQuery>(q =>
                    q.SubjectId == subjectId && q.IsOperationalUser && q.ClientId == "partner-app"
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Failure(Error.Unauthorized(ErrorCodes.AccountLocked, "Locked")));

        var tokenPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(OpenIddictConstants.Claims.Subject, subjectId.ToString()),
                    new Claim("operational_user", "true"),
                ],
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            )
        );

        var controller = CreateOidcServerController(
            mediator,
            new EphemeralDataProtectionProvider(),
            new OpenIddictRequest
            {
                GrantType = OpenIddictConstants.GrantTypes.RefreshToken,
                ClientId = "partner-app",
            },
            authScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            authenticatedPrincipal: tokenPrincipal,
            method: HttpMethods.Post
        );

        var actionResult = await controller.Exchange();

        var forbid = actionResult.Should().BeOfTypeAndWhich<ForbidResult>().Subject;
        forbid
            .AuthenticationSchemes.Should()
            .Contain(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        forbid
            .Properties!.Items[OpenIddictServerAspNetCoreConstants.Properties.Error]
            .Should()
            .Be(OpenIddictConstants.Errors.InvalidGrant);
    }

    [Fact]
    public async Task Exchange_ClientCredentials_ShouldReturnInvalidClient_WhenOAuthAppInactive()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Is<ValidateOidcClientCredentialsQuery>(q => q.ClientId == "disabled-client"),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<OidcClientCredentialsValidationDto>(
                    Error.Unauthorized(ErrorCodes.Forbidden, "Inactive client")
                )
            );

        var controller = CreateOidcServerController(
            mediator,
            new EphemeralDataProtectionProvider(),
            new OpenIddictRequest
            {
                GrantType = OpenIddictConstants.GrantTypes.ClientCredentials,
                ClientId = "disabled-client",
            },
            authScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            authenticatedPrincipal: null,
            method: HttpMethods.Post
        );

        var actionResult = await controller.Exchange();

        var forbid = actionResult.Should().BeOfTypeAndWhich<ForbidResult>().Subject;
        forbid
            .AuthenticationSchemes.Should()
            .Contain(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        forbid
            .Properties!.Items[OpenIddictServerAspNetCoreConstants.Properties.Error]
            .Should()
            .Be(OpenIddictConstants.Errors.InvalidClient);
    }

    [Theory]
    [InlineData(nameof(CustomerAccountAuthController.VerifyEmail), "Login")]
    [InlineData(nameof(CustomerAccountAuthController.VerifyPhone), "Login")]
    [InlineData(nameof(CustomerAccountAuthController.SendEmailVerification), "password-reset")]
    [InlineData(nameof(CustomerAccountAuthController.SendPhoneVerification), "phone-otp-send")]
    public void UserVerificationEndpoints_ShouldDeclareRegisteredRateLimitingPolicies(
        string methodName,
        string expectedPolicy
    )
    {
        var method = typeof(CustomerAccountAuthController).GetMethod(methodName);
        var attr = method?.GetCustomAttribute<EnableRateLimitingAttribute>();

        attr.Should().NotBeNull();
        attr!.PolicyName.Should().Be(expectedPolicy);
    }

    [Fact]
    public async Task SendVerificationEndpoints_ShouldAlwaysReturnUniform202Accepted()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<SendEmailVerificationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OtpSendResponse(false, "Already verified", 60)));
        mediator
            .Send(Arg.Any<SendPhoneVerificationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OtpSendResponse(false, "Already verified", 60)));

        var controller = new CustomerAccountAuthController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var emailResult = await controller.SendEmailVerification(
            new SendEmailVerificationRequest("user@club.com")
        );
        var emailAccepted = emailResult.Should().BeOfTypeAndWhich<AcceptedResult>().Subject;
        emailAccepted
            .Value.Should()
            .BeOfTypeAndWhich<OtpSendResponse>()
            .Subject.Sent.Should()
            .BeTrue();

        var phoneResult = await controller.SendPhoneVerification(
            new SendPhoneVerificationRequest("+201000000001")
        );
        var phoneAccepted = phoneResult.Should().BeOfTypeAndWhich<AcceptedResult>().Subject;
        phoneAccepted
            .Value.Should()
            .BeOfTypeAndWhich<OtpSendResponse>()
            .Subject.Sent.Should()
            .BeTrue();
    }

    private static OidcServerController CreateOidcServerController(
        ISender mediator,
        IDataProtectionProvider dataProtection,
        OpenIddictRequest oidcRequest,
        string authScheme,
        ClaimsPrincipal? authenticatedPrincipal,
        string method,
        Dictionary<string, StringValues>? formValues = null,
        string? cookieHeader = null
    )
    {
        var authService = Substitute.For<IAuthenticationService>();
        authService
            .AuthenticateAsync(Arg.Any<HttpContext>(), authScheme)
            .Returns(
                authenticatedPrincipal is not null
                    ? AuthenticateResult.Success(
                        new AuthenticationTicket(authenticatedPrincipal, authScheme)
                    )
                    : AuthenticateResult.NoResult()
            );

        var services = new ServiceCollection();
        services.AddSingleton(authService);
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };
        httpContext.Request.Method = method;
        if (!string.IsNullOrEmpty(cookieHeader))
        {
            httpContext.Request.Headers.Cookie = cookieHeader;
        }
        if (formValues is not null)
        {
            httpContext.Request.ContentType = "application/x-www-form-urlencoded";
            httpContext.Request.Form = new FormCollection(formValues);
        }

        httpContext.Features.Set(
            new OpenIddictServerAspNetCoreFeature
            {
                Transaction = new OpenIddictServerTransaction { Request = oidcRequest },
            }
        );

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["OpenIddict:FrontendBaseUrl"] = "http://localhost:3000",
                }
            )
            .Build();

        return new OidcServerController(
            Substitute.For<IOpenIddictApplicationManager>(),
            config,
            dataProtection,
            NullLogger<OidcServerController>.Instance,
            mediator
        )
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
    }
}

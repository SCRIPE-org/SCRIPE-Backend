using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Options;
using Identity.Application.Queries.GetOidcIdentity;
using Identity.Application.Queries.OAuthApplication;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Unit tests verifying <c>OpenIddict:FrontendBaseUrl</c> decoupling for interactive OIDC login
/// and consent UI redirects (<c>GAP-03</c>) with safe rollback to platform URLs when disabled.
/// </summary>
public sealed class OidcInteractiveUrlDecouplingTests
{
    [Fact]
    public async Task OidcLogin_UsesCanonicalOpenIddictFrontendBaseUrl_WhenDecoupleFlagEnabled()
    {
        var mediator = Substitute.For<ISender>();
        var resolver = Substitute.For<ITenantUrlResolver>();
        resolver.GetPlatformUrl(string.Empty).Returns("https://admin.scripe.org");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Tenancy:FrontendBaseUrl"] = "https://admin.scripe.org",
                    ["Tenancy:AuthBaseUrl"] = "https://auth.scripe.org",
                    ["OpenIddict:FrontendBaseUrl"] = "https://auth.scripe.org",
                }
            )
            .Build();

        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.IsLocalUrl(Arg.Any<string>()).Returns(true);

        var decoupledCtrl = new OidcLoginController(
            mediator,
            config,
            MsOptions.Create(new BrandingSettings()),
            resolver,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    DecoupleIdpInteractiveFrontendUrl = true,
                }
            ),
            MsOptions.Create(
                new TenancySettings
                {
                    FrontendBaseUrl = "https://admin.scripe.org",
                    AuthBaseUrl = "https://auth.scripe.org",
                }
            )
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = urlHelper,
        };

        var decoupledResult = await decoupledCtrl.Login("/connect/authorize?client_id=c1");
        var redirect = decoupledResult.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().StartWith("https://auth.scripe.org/login?redirect=");

        // Rollback when flag disabled keeps legacy platform URL priority
        var legacyCtrl = new OidcLoginController(
            mediator,
            config,
            MsOptions.Create(new BrandingSettings()),
            resolver,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    DecoupleIdpInteractiveFrontendUrl = false,
                }
            )
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = urlHelper,
        };

        var legacyResult = await legacyCtrl.Login("/connect/authorize?client_id=c1");
        var legacyRedirect = legacyResult.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        legacyRedirect.Url.Should().StartWith("https://admin.scripe.org/login?redirect=");
    }

    [Fact]
    public async Task OidcServer_AuthorizeConsentRedirect_UsesOpenIddictFrontendBaseUrl_WhenDecoupled()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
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

        var branding = new BrandingSettings();
        var authService = Substitute.For<IAuthenticationService>();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim("tenantId", tenantId.ToString()),
                ],
                "OidcSession"
            )
        );
        authService
            .AuthenticateAsync(Arg.Any<HttpContext>(), "OidcSession")
            .Returns(
                AuthenticateResult.Success(new AuthenticationTicket(principal, "OidcSession"))
            );

        var services = new ServiceCollection();
        services.AddSingleton(authService);
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Headers.Cookie = $"{branding.RefreshTokenCookie}=rt-1";
        httpContext.Features.Set(
            new OpenIddictServerAspNetCoreFeature
            {
                Transaction = new OpenIddictServerTransaction
                {
                    Request = new OpenIddictRequest
                    {
                        ClientId = "partner-app",
                        Scope = "openid profile",
                        RedirectUri = "https://partner.example.com/callback",
                        ResponseType = OpenIddictConstants.ResponseTypes.Code,
                    },
                },
            }
        );

        var resolver = Substitute.For<ITenantUrlResolver>();
        resolver
            .GetFrontendBaseUrlAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("https://portal.club.com");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["OpenIddict:FrontendBaseUrl"] = "https://auth.scripe.org",
                }
            )
            .Build();

        var ctrl = new OidcServerController(
            Substitute.For<IOpenIddictApplicationManager>(),
            config,
            new EphemeralDataProtectionProvider(),
            NullLogger<OidcServerController>.Instance,
            mediator,
            MsOptions.Create(new BrandingSettings()),
            resolver,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    DecoupleIdpInteractiveFrontendUrl = true,
                }
            )
        )
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await ctrl.Authorize();
        var redirect = result.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().StartWith("https://auth.scripe.org/authorize?");
    }
}

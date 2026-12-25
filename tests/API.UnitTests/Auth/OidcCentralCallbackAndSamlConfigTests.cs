using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Unit tests verifying central OIDC GET callback routing (<c>GAP-01</c>),
/// browser PKCE verifier suppression (<c>SEC-FED-01</c>), sanitized IdP error redirects,
/// production SAML/relay fail-closed secret checks, and SAML Host-fallback removal (<c>SEC-SAML-01</c>).
/// </summary>
public sealed class OidcCentralCallbackAndSamlConfigTests
{
    private static WebApplicationBuilder CreateProductionBuilder()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "unit-test-jwt-signing-secret-with-32-chars",
                ["IdEncryption:Key"] = "unit-test-id-encryption-secret-with-32-chars",
                ["Database:ConnectionString"] = "Host=localhost;Database=test",
                ["Csrf:Secret"] = "unit-test-csrf-secret-with-at-least-32-chars",
                ["SignupSecurity:HmacKey"] = "unit-test-signup-secret-with-at-least-32-chars",
                ["Security:InternalApiKey"] = "unit-test-internal-api-key-with-at-least-32-chars",
                ["Verification:VerifierKey"] = "unit-test-dedicated-otp-verifier-key-32-characters",
                ["Email:Mode"] = "Dev",
                ["Saml:SpBaseUrl"] = "https://api.scripe.org",
                ["Saml:IdpEntityId"] = "https://api.scripe.org/api/v1/auth/saml/metadata",
            }
        );
        return builder;
    }

    [Fact]
    public async Task OidcChallenge_OmitsCodeVerifierWhenCentralCallbackEnabled_AndRetainsWhenDisabled()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<InitiateOidcChallengeCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var cmd = ci.ArgAt<InitiateOidcChallengeCommand>(0);
                cmd.CallbackUrl.Should().Be("https://api.scripe.org/api/v1/auth/oidc/callback");
                return Result.Success(
                    new OidcChallengeResultDto("https://idp.example/auth", null, "state-1")
                );
            });

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Saml:SpBaseUrl"] = "https://api.scripe.org" }
            )
            .Build();

        var centralCtrl = new OidcClientController(
            mediator,
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableCentralOidcGetCallback = true }
            ),
            MsOptions.Create(
                new TenancySettings
                {
                    FrontendBaseUrl = "https://admin.scripe.org",
                    AuthBaseUrl = "https://auth.scripe.org",
                }
            ),
            configuration: config
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var nonce = ExternalAuthTokenHash.NewToken();
        var bindingHash = ExternalAuthTokenHash.HashBase64Url(nonce);
        var centralResp = await centralCtrl.Challenge(
            new OidcChallengeRequest(
                "enc-idp",
                ReturnOrigin: "https://portal.club.com",
                ReturnPath: "/members",
                StaySignedIn: true,
                BrowserBindingHash: bindingHash
            ),
            CancellationToken.None
        );
        var ok = centralResp.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        var json = JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("authorizationUrl");
        json.Should().Contain("state-1");
        json.Should().NotContain("codeVerifier");

        var legacyMediator = Substitute.For<ISender>();
        legacyMediator
            .Send(Arg.Any<InitiateOidcChallengeCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcChallengeResultDto("https://idp.example/auth", "pkce-legacy", "state-2")
                )
            );
        var legacyCtrl = new OidcClientController(
            legacyMediator,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = false,
                    EnableCentralOidcGetCallback = false,
                }
            )
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var legacyOk = (
            await legacyCtrl.Challenge(
                new OidcChallengeRequest("enc-idp", "https://admin.scripe.org/callback"),
                CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject;
        JsonSerializer.Serialize(legacyOk.Value).Should().Contain("pkce-legacy");
    }

    [Fact]
    public async Task OidcCallbackGet_RoutesWorkspaceContinue_VerifiedOriginSuccess_AndSanitizedError()
    {
        var stateStore = Substitute.For<IExternalAuthStateStore>();
        var handoffStore = Substitute.For<IExternalAuthHandoffStore>();
        handoffStore
            .CreateAsync(Arg.Any<ExternalAuthHandoffTicket>(), Arg.Any<CancellationToken>())
            .Returns(new IssuedHandoffHandle("h-code", "h-state", DateTime.UtcNow.AddSeconds(120)));

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.club.com", Arg.Any<CancellationToken>())
            .Returns(true);

        var mediator = Substitute.For<ISender>();
        var opts = MsOptions.Create(
            new CentralFederationOptions
            {
                Enabled = true,
                EnableCentralOidcGetCallback = true,
                EnableUnifiedHandoffTicket = true,
            }
        );
        var tenancy = MsOptions.Create(
            new TenancySettings
            {
                FrontendBaseUrl = "https://admin.scripe.org",
                AuthBaseUrl = "https://auth.scripe.org",
            }
        );
        var ctrl = new OidcClientController(
            mediator,
            opts,
            tenancy,
            stateStore,
            handoffStore,
            redirectValidator
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcAuthResult(
                        RequiresWorkspaceSelection: true,
                        Type: "user",
                        Token: "ws-tok",
                        ReturnOrigin: "https://portal.club.com",
                        ReturnPath: "/events"
                    )
                )
            );

        var cont = (
            await ctrl.CallbackGet("auth-code", "state-ws", null, null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        cont.Url.Should().Be("https://auth.scripe.org/sso/continue?code=h-code&state=h-state");

        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcAuthResult(
                        RequiresWorkspaceSelection: false,
                        Type: "user",
                        AccessToken: "jwt-1",
                        RefreshToken: "ref-1",
                        ReturnOrigin: "https://portal.club.com",
                        ReturnPath: "/events"
                    )
                )
            );

        var done = (
            await ctrl.CallbackGet("auth-code", "state-ok", null, null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        done.Url.Should().Be("https://portal.club.com/sso/callback?code=h-code&state=h-state");

        stateStore
            .ConsumeAsync("state-err", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthStateTicket
                {
                    Protocol = "oidc",
                    IdentityProviderId = Guid.NewGuid(),
                    Purpose = "login",
                    Nonce = "n",
                    RedirectUri = "r",
                    ReturnOrigin = "https://portal.club.com",
                }
            );
        var errRedirect = (
            await ctrl.CallbackGet(
                null,
                "state-err",
                "access_denied",
                "<script>alert(1)</script>",
                CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        errRedirect
            .Url.Should()
            .Be("https://portal.club.com/sso/callback?error_code=access_denied&state=state-err");
        errRedirect.Url.Should().NotContain("alert");

        var disabledCtrl = new OidcClientController(
            mediator,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    EnableCentralOidcGetCallback = false,
                }
            )
        );
        (await disabledCtrl.CallbackGet("c", "s", null, null, CancellationToken.None))
            .Should()
            .BeOfType<NotFoundResult>();
    }

    [Theory]
    [InlineData("Saml:SpBaseUrl")]
    [InlineData("Saml:IdpEntityId")]
    public void ValidateProductionSecrets_RejectsMissingSamlAuthority(string missingKey)
    {
        var builder = CreateProductionBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { [missingKey] = null }
        );

        var act = () => builder.ValidateProductionSecrets();
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("change-this-relay-secret-with-over-32-chars")]
    [InlineData("too-short-secret")]
    public void ValidateProductionSecrets_RejectsWeakRelayHmacSecretWhenFlagEnabled(
        string? relaySecret
    )
    {
        var builder = CreateProductionBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay"] =
                    "true",
                ["Authentication:CentralFederation:SessionRelayHmacSecret"] = relaySecret,
            }
        );

        var act = () => builder.ValidateProductionSecrets();
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task SamlServices_FailClosedWithoutConfiguredAuthorityInProduction()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString("evil-attacker.test");
        accessor.HttpContext.Returns(ctx);

        var emptyCfg = new ConfigurationBuilder().Build();
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var providerId = Guid.NewGuid();
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo
            .GetByIdAsync(providerId, Arg.Any<CancellationToken>())
            .Returns(
                new IdentityProvider
                {
                    Id = providerId,
                    Protocol = "saml",
                    IsActive = true,
                    SamlSsoUrl = "https://idp.example/sso",
                    SamlIdpEntityId = "https://idp.example",
                    SamlCertificate = Convert.ToBase64String(
                        SecurityCertificateLoader
                            .CreateSelfSigned("CN=TestIdp")
                            .Export(X509ContentType.Cert)
                    ),
                }
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        var samlClient = new SamlClientService(
            accessor,
            enc,
            idpRepo,
            Substitute.For<IExternalAuthStateStore>(),
            Substitute.For<IExternalRedirectUriValidator>(),
            Substitute.For<ITenantUrlResolver>(),
            emptyCfg,
            NullLogger<SamlClientService>.Instance,
            hostEnvironment: prodEnv
        );

        var res = await samlClient.CreateLoginRequestUrlAsync(providerId);
        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be("Auth.SamlSpBaseUrlMissing");

        var samlServer = new SamlServerService(
            accessor,
            emptyCfg,
            prodEnv,
            NullLogger<SamlServerService>.Instance
        );
        Action act = () => _ = samlServer.GetMetadata();
        act.Should().Throw<InvalidOperationException>();
    }
}

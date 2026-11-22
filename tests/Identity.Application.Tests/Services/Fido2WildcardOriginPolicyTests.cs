using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Services;

/// <summary>
/// Regression and security policy tests verifying strict single-label FIDO2 wildcard origin
/// matching, scheme/port/UserInfo validation, and strict Origin header enforcement on state-changing ceremonies.
/// </summary>
public sealed class Fido2WildcardOriginPolicyTests
{
    private const string InternalOrigin = "https://scripe.admin.scripe.org";
    private const string AdminWildcard = "https://*.admin.scripe.org";
    private const string RootWildcard = "https://*.scripe.org";
    private const string RpId = "admin.scripe.org";

    private static Fido2PasskeyService CreateService(
        Action<HttpRequest>? configureRequest = null,
        bool isDevelopment = false,
        WebAuthnOptions? optionsOverride = null
    )
    {
        var opts =
            optionsOverride
            ?? new WebAuthnOptions
            {
                RpId = RpId,
                AllowedRpIds = [RpId],
                RpName = "SCRIPE",
                Origin = "https://admin.scripe.org",
                AllowedOrigins =
                [
                    "https://admin.scripe.org",
                    AdminWildcard,
                    "http://localhost:3000",
                    "http://*.localhost:3000",
                ],
                Timeout = 60000,
                Attestation = "none",
                UserVerification = "required",
            };

        var httpContext = new DefaultHttpContext();
        if (configureRequest is not null)
        {
            httpContext.Request.Method = HttpMethods.Post;
            httpContext.Request.Scheme = "https";
            httpContext.Request.Host = new HostString("api.scripe.org");
            configureRequest(httpContext.Request);
        }

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(
            isDevelopment ? Environments.Development : Environments.Production
        );

        return new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            accessor,
            NullLogger<Fido2PasskeyService>.Instance,
            Microsoft.Extensions.Options.Options.Create(opts),
            hostEnv
        );
    }

    private static (
        byte[] CredentialId,
        ECDsa Ecdsa,
        string AttestationObjectB64Url,
        string ClientDataJsonB64Url
    ) CreateSyntheticRegistrationResponse(string optionsJson, string origin, string rpId)
    {
        using var doc = JsonDocument.Parse(optionsJson);
        var challengeB64Url = doc.RootElement.GetProperty("challenge").GetString()!;

        var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdsa.ExportParameters(false);
        var coseWriter = new CborWriter();
        coseWriter.WriteStartMap(5);
        coseWriter.WriteInt32(1);
        coseWriter.WriteInt32(2);
        coseWriter.WriteInt32(3);
        coseWriter.WriteInt32(-7);
        coseWriter.WriteInt32(-1);
        coseWriter.WriteInt32(1);
        coseWriter.WriteInt32(-2);
        coseWriter.WriteByteString(p.Q.X!);
        coseWriter.WriteInt32(-3);
        coseWriter.WriteByteString(p.Q.Y!);
        coseWriter.WriteEndMap();
        var cosePubKey = coseWriter.Encode();

        var credId = RandomNumberGenerator.GetBytes(32);
        var rpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(rpId));
        var aaguidBytes = Guid.Parse("6028b017-b1d4-4c02-b4b3-afcdafc96bb2")
            .ToByteArray(bigEndian: true);

        var authData = new List<byte>();
        authData.AddRange(rpIdHash);
        authData.Add(0x5D);
        authData.AddRange([0, 0, 0, 1]);
        authData.AddRange(aaguidBytes);
        authData.Add((byte)((credId.Length >> 8) & 0xFF));
        authData.Add((byte)(credId.Length & 0xFF));
        authData.AddRange(credId);
        authData.AddRange(cosePubKey);

        var attWriter = new CborWriter();
        attWriter.WriteStartMap(3);
        attWriter.WriteTextString("fmt");
        attWriter.WriteTextString("none");
        attWriter.WriteTextString("attStmt");
        attWriter.WriteStartMap(0);
        attWriter.WriteEndMap();
        attWriter.WriteTextString("authData");
        attWriter.WriteByteString(authData.ToArray());
        attWriter.WriteEndMap();

        var clientData = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                type = "webauthn.create",
                challenge = challengeB64Url,
                origin,
            }
        );

        return (
            credId,
            ecdsa,
            WebAuthnChallengeHelper.ToBase64Url(attWriter.Encode()),
            WebAuthnChallengeHelper.ToBase64Url(clientData)
        );
    }

    private static (
        string AuthenticatorDataB64Url,
        string ClientDataJsonB64Url,
        string SignatureB64Url
    ) CreateSyntheticAssertionResponse(
        string optionsJson,
        string origin,
        string rpId,
        ECDsa ecdsa,
        uint signCount
    )
    {
        using var doc = JsonDocument.Parse(optionsJson);
        var challengeB64Url = doc.RootElement.GetProperty("challenge").GetString()!;

        var rpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(rpId));
        var authData = new byte[37];
        Array.Copy(rpIdHash, authData, 32);
        authData[32] = 0x1D; // UP(1) | UV(4) | BE(8) | BS(16)
        authData[33] = (byte)((signCount >> 24) & 0xFF);
        authData[34] = (byte)((signCount >> 16) & 0xFF);
        authData[35] = (byte)((signCount >> 8) & 0xFF);
        authData[36] = (byte)(signCount & 0xFF);

        var clientData = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                type = "webauthn.get",
                challenge = challengeB64Url,
                origin,
            }
        );
        var clientHash = SHA256.HashData(clientData);
        var toSign = new byte[authData.Length + clientHash.Length];
        Array.Copy(authData, toSign, authData.Length);
        Array.Copy(clientHash, 0, toSign, authData.Length, clientHash.Length);

        var signature = ecdsa.SignData(
            toSign,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence
        );

        return (
            WebAuthnChallengeHelper.ToBase64Url(authData),
            WebAuthnChallengeHelper.ToBase64Url(clientData),
            WebAuthnChallengeHelper.ToBase64Url(signature)
        );
    }

    /// <summary>
    /// Verifies that valid single-label subdomain origins satisfy configured wildcard rules.
    /// </summary>
    /// <param name="candidateOrigin">The candidate WebAuthn origin to evaluate.</param>
    /// <param name="pattern">The allowed origin pattern.</param>
    [Theory]
    [InlineData("https://scripe.admin.scripe.org", AdminWildcard)]
    [InlineData("https://ahly.admin.scripe.org", AdminWildcard)]
    [InlineData("HTTPS://SCRIPE.Admin.Scripe.Org", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org:443", AdminWildcard)]
    [InlineData("https://app.scripe.org", RootWildcard)]
    [InlineData("https://admin.scripe.org", "https://admin.scripe.org")]
    [InlineData("https://scripe.admin.scripe.org:8443", "https://*.admin.scripe.org:8443")]
    public void IsOriginAllowed_AcceptsValidSingleLabelWildcardAndExactOrigins(
        string candidateOrigin,
        string pattern
    )
    {
        Fido2PasskeyService
            .IsOriginAllowed(candidateOrigin, [pattern], allowHttpLocalhost: false)
            .Should()
            .BeTrue();
    }

    /// <summary>
    /// Verifies that multi-label subdomains, label-boundary spoofing, scheme downgrades,
    /// port mismatches, UserInfo authority injection, fragments, queries, and paths are rejected.
    /// </summary>
    /// <param name="maliciousOrigin">The candidate origin expected to fail validation.</param>
    /// <param name="pattern">The configured allowed origin pattern.</param>
    [Theory]
    // Multi-label wildcard bypass attempts (wildcard * matches single DNS label only)
    [InlineData("https://evil.sub.admin.scripe.org", AdminWildcard)]
    [InlineData("https://a.b.admin.scripe.org", AdminWildcard)]
    [InlineData("https://a.b.scripe.org", RootWildcard)]
    // Suffix / label boundary spoofing & apex without explicit apex allowlist
    [InlineData("https://eviladmin.scripe.org", AdminWildcard)]
    [InlineData("https://evilscripe.org", RootWildcard)]
    [InlineData("https://scripe.admin.scripe.org.evil.com", AdminWildcard)]
    [InlineData("https://admin.scripe.org", AdminWildcard)]
    [InlineData("https://.admin.scripe.org", AdminWildcard)]
    [InlineData("https://-bad.admin.scripe.org", AdminWildcard)]
    [InlineData("https://bad-.admin.scripe.org", AdminWildcard)]
    [InlineData("https://bad_label.admin.scripe.org", AdminWildcard)]
    // Scheme downgrade
    [InlineData("http://scripe.admin.scripe.org", AdminWildcard)]
    [InlineData("http://scripe.admin.scripe.org", "http://*.admin.scripe.org")]
    // Port mismatch
    [InlineData("https://scripe.admin.scripe.org:8443", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org", "https://*.admin.scripe.org:8443")]
    // UserInfo / fragments / queries / paths / control chars
    [InlineData("https://user@scripe.admin.scripe.org", AdminWildcard)]
    [InlineData("https://user:pass@scripe.admin.scripe.org", AdminWildcard)]
    [InlineData("https://@scripe.admin.scripe.org", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org#frag", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org?x=1", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org/login", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org/", AdminWildcard)]
    [InlineData("https://scripe.admin.scripe.org\n", AdminWildcard)]
    public void IsOriginAllowed_RejectsMultiLabelSchemeDowngradePortMismatchAndMalformedOrigins(
        string maliciousOrigin,
        string pattern
    )
    {
        Fido2PasskeyService
            .IsOriginAllowed(maliciousOrigin, [pattern], allowHttpLocalhost: false)
            .Should()
            .BeFalse();
    }

    /// <summary>
    /// Verifies that HTTP localhost wildcard dev origins are accepted only in development mode
    /// and never in production, and that non-localhost HTTP wildcards remain blocked in development.
    /// </summary>
    [Fact]
    public void IsOriginAllowed_AllowsHttpLocalhostOnlyInDevelopment_AndEnforcesSingleLabel()
    {
        string[] devPatterns = ["http://localhost:3000", "http://*.localhost:3000"];

        Fido2PasskeyService
            .IsOriginAllowed("http://scripe.localhost:3000", devPatterns, allowHttpLocalhost: true)
            .Should()
            .BeTrue();
        Fido2PasskeyService
            .IsOriginAllowed("http://localhost:3000", devPatterns, allowHttpLocalhost: true)
            .Should()
            .BeTrue();

        Fido2PasskeyService
            .IsOriginAllowed("http://a.b.localhost:3000", devPatterns, allowHttpLocalhost: true)
            .Should()
            .BeFalse();
        Fido2PasskeyService
            .IsOriginAllowed("http://scripe.localhost:3001", devPatterns, allowHttpLocalhost: true)
            .Should()
            .BeFalse();
        Fido2PasskeyService
            .IsOriginAllowed(
                "http://scripe.admin.scripe.org",
                ["http://*.admin.scripe.org"],
                allowHttpLocalhost: true
            )
            .Should()
            .BeFalse();

        Fido2PasskeyService
            .IsOriginAllowed("http://scripe.localhost:3000", devPatterns, allowHttpLocalhost: false)
            .Should()
            .BeFalse();
        Fido2PasskeyService
            .IsOriginAllowed("http://localhost:3000", devPatterns, allowHttpLocalhost: false)
            .Should()
            .BeFalse();
    }

    /// <summary>
    /// Verifies that challenge generation accepts a valid wildcard subdomain origin and
    /// state-changing verification rejects Referer-only or missing Origin HTTP requests.
    /// </summary>
    [Fact]
    public async Task Ceremonies_AcceptWildcardSubdomainWithOrigin_AndRejectRefererOnlyStateChanges()
    {
        var beginService = CreateService(req => req.Headers.Origin = InternalOrigin);

        var regBegin = await beginService.BeginRegistrationWithModeAsync(
            Guid.NewGuid(),
            "seif@scripe.org",
            "Seif",
            []
        );
        regBegin.ResolvedOrigin.Should().Be(InternalOrigin);
        regBegin.Options.RpId.Should().Be(RpId);

        var (credId, ecdsa, attB64Url, regClientDataB64Url) = CreateSyntheticRegistrationResponse(
            regBegin.OptionsJson,
            InternalOrigin,
            RpId
        );

        // Referer-only HTTP request MUST be rejected on state-changing registration completion.
        var refererOnlyCompleteService = CreateService(req =>
            req.Headers.Referer = $"{InternalOrigin}/settings/passkeys"
        );
        var regRefererAct = () =>
            refererOnlyCompleteService.CompleteRegistrationWithOptionsAsync(
                regBegin.OptionsJson,
                credId,
                attB64Url,
                regClientDataB64Url,
                expectedOrigin: InternalOrigin
            );
        await regRefererAct.Should().ThrowAsync<InvalidOperationException>();

        // Missing Origin and Referer on active HTTP request MUST also be rejected.
        var missingOriginService = CreateService(_ => { });
        var regMissingAct = () =>
            missingOriginService.CompleteRegistrationWithOptionsAsync(
                regBegin.OptionsJson,
                credId,
                attB64Url,
                regClientDataB64Url,
                expectedOrigin: InternalOrigin
            );
        await regMissingAct.Should().ThrowAsync<InvalidOperationException>();

        // Mismatched valid sibling subdomain Origin MUST be rejected.
        var siblingOriginService = CreateService(req =>
            req.Headers.Origin = "https://ahly.admin.scripe.org"
        );
        var regMismatchAct = () =>
            siblingOriginService.CompleteRegistrationWithOptionsAsync(
                regBegin.OptionsJson,
                credId,
                attB64Url,
                regClientDataB64Url,
                expectedOrigin: InternalOrigin
            );
        await regMismatchAct.Should().ThrowAsync<InvalidOperationException>();

        // Explicit matching Origin succeeds.
        var completeService = CreateService(req => req.Headers.Origin = InternalOrigin);
        var regVerified = await completeService.CompleteRegistrationWithOptionsAsync(
            regBegin.OptionsJson,
            credId,
            attB64Url,
            regClientDataB64Url,
            expectedOrigin: InternalOrigin
        );
        regVerified.CredentialId.Should().Equal(credId);

        // Begin authentication permits Referer origin fallback when Origin header is absent.
        var authBeginRefererService = CreateService(req =>
            req.Headers.Referer = $"{InternalOrigin}/login"
        );
        var authBegin = await authBeginRefererService.BeginAuthenticationWithOptionsAsync([
            (credId, "internal"),
        ]);
        authBegin.ResolvedOrigin.Should().Be(InternalOrigin);
        authBegin.Options.RpId.Should().Be(RpId);

        var (authDataB64Url, authClientDataB64Url, sigB64Url) = CreateSyntheticAssertionResponse(
            authBegin.OptionsJson,
            InternalOrigin,
            RpId,
            ecdsa,
            signCount: 2
        );

        // Referer-only HTTP request MUST be rejected on state-changing assertion verification.
        var authRefererAct = () =>
            refererOnlyCompleteService.VerifyAssertionWithOptionsAsync(
                authBegin.OptionsJson,
                credId,
                regVerified.PublicKey,
                regVerified.SignCount,
                authDataB64Url,
                authClientDataB64Url,
                sigB64Url,
                expectedOrigin: InternalOrigin
            );
        await authRefererAct.Should().ThrowAsync<InvalidOperationException>();

        // Explicit matching Origin succeeds.
        var verifyResult = await completeService.VerifyAssertionWithOptionsAsync(
            authBegin.OptionsJson,
            credId,
            regVerified.PublicKey,
            regVerified.SignCount,
            authDataB64Url,
            authClientDataB64Url,
            sigB64Url,
            expectedOrigin: InternalOrigin
        );
        verifyResult.NewSignCount.Should().Be(2);
    }

    /// <summary>
    /// Verifies that <see cref="BeginPasskeyAuthenticationHandler"/> translates rejected WebAuthn
    /// origins into a structured validation failure instead of throwing an unhandled exception.
    /// </summary>
    [Fact]
    public async Task BeginPasskeyAuthenticationHandler_ReturnsValidationFailure_WhenOriginRejected()
    {
        var adminRepo = Substitute.For<IAdminRepository>();
        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var service = CreateService(req =>
            req.Headers.Origin = "https://evil.sub.admin.scripe.org"
        );

        var handler = new BeginPasskeyAuthenticationHandler(
            adminRepo,
            passkeyRepo,
            challengeRepo,
            unitOfWork,
            service,
            NullLogger<BeginPasskeyAuthenticationHandler>.Instance
        );

        var result = await handler.Handle(
            new BeginPasskeyAuthenticationCommand(Identifier: null, TenantId: null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await challengeRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<WebAuthnChallenge>(), Arg.Any<CancellationToken>());
    }
}

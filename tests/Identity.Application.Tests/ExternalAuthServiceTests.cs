using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Identity.Domain.Enums;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Application.Tests;

/// <summary>
/// Security regression tests for <see cref="ExternalAuthService"/> covering SEC-01:
/// cryptographic Apple &amp; Microsoft JWKS ID-token validation, Entra nOAuth prevention,
/// Facebook <c>debug_token</c> <c>app_id</c> &amp; unverified email enforcement, Google audience/verification checks,
/// and per-request <see cref="HttpRequestMessage"/> usage without mutating shared <see cref="HttpClient"/> headers.
/// </summary>
public sealed class ExternalAuthServiceTests
{
    private const string AppleClientId = "org.scripe.apple.client";
    private const string MicrosoftClientId = "ms-client-id-123";
    private const string FacebookAppId = "fb-app-999";
    private const string FacebookAppSecret = "fb-secret-xyz";
    private const string GoogleClientId = "google-client-456.apps.googleusercontent.com";

    [Fact]
    public async Task Apple_ShouldRejectUnsignedOrWrongKeyJwt()
    {
        using var trustedRsa = RSA.Create(2048);
        using var attackerRsa = RSA.Create(2048);
        var jwksJson = BuildJwksJson(trustedRsa, "apple-kid-1");

        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url == "https://appleid.apple.com/.well-known/openid-configuration")
            {
                return JsonResponse(
                    new
                    {
                        issuer = "https://appleid.apple.com",
                        jwks_uri = "https://appleid.apple.com/auth/keys",
                    }
                );
            }

            if (url == "https://appleid.apple.com/auth/keys")
            {
                return RawJsonResponse(jwksJson);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = CreateSut(handler);

        // 1. Unsigned JWT (raw Base64 payload forgery)
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(
            """{"iss":"https://appleid.apple.com","aud":"org.scripe.apple.client","sub":"apple-sub-1","email":"victim@club.com","email_verified":"true"}"""
        );
        var unsignedJwt = $"{header}.{payload}.";
        (await sut.ValidateTokenAsync("apple", unsignedJwt)).Should().BeNull();

        // 2. Signed with attacker's RSA key (not in Apple JWKS)
        var forgedJwt = CreateSignedJwt(
            attackerRsa,
            "apple-kid-1",
            "https://appleid.apple.com",
            AppleClientId,
            new Dictionary<string, object>
            {
                ["sub"] = "apple-sub-1",
                ["email"] = "victim@club.com",
                ["email_verified"] = "true",
            }
        );
        (await sut.ValidateTokenAsync("apple", forgedJwt)).Should().BeNull();
    }

    [Fact]
    public async Task Apple_ShouldValidateJwksSignatureIssuerAudienceAndEmailVerified()
    {
        using var rsa = RSA.Create(2048);
        var jwksJson = BuildJwksJson(rsa, "apple-kid-2");

        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url == "https://appleid.apple.com/.well-known/openid-configuration")
            {
                return JsonResponse(
                    new
                    {
                        issuer = "https://appleid.apple.com",
                        jwks_uri = "https://appleid.apple.com/auth/keys",
                    }
                );
            }

            return url == "https://appleid.apple.com/auth/keys"
                ? RawJsonResponse(jwksJson)
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = CreateSut(handler);

        var validJwt = CreateSignedJwt(
            rsa,
            "apple-kid-2",
            "https://appleid.apple.com",
            AppleClientId,
            new Dictionary<string, object>
            {
                ["sub"] = "apple-user-42",
                ["email"] = "athlete@club.com",
                ["email_verified"] = "true",
            }
        );

        var user = await sut.ValidateTokenAsync("apple", validJwt);
        user.Should().NotBeNull();
        user!.Provider.Should().Be(AuthProvider.Apple);
        user.ProviderId.Should().Be("apple-user-42");
        user.Email.Should().Be("athlete@club.com");
        user.EmailVerified.Should().BeTrue();

        var unverifiedJwt = CreateSignedJwt(
            rsa,
            "apple-kid-2",
            "https://appleid.apple.com",
            AppleClientId,
            new Dictionary<string, object>
            {
                ["sub"] = "apple-user-42",
                ["email"] = "athlete@club.com",
                ["email_verified"] = "false",
            }
        );

        var unverified = await sut.ValidateTokenAsync("apple", unverifiedJwt);
        unverified.Should().NotBeNull();
        unverified!.EmailVerified.Should().BeFalse();

        var wrongAudienceJwt = CreateSignedJwt(
            rsa,
            "apple-kid-2",
            "https://appleid.apple.com",
            "other-client",
            new Dictionary<string, object> { ["sub"] = "apple-user-42" }
        );
        (await sut.ValidateTokenAsync("apple", wrongAudienceJwt)).Should().BeNull();
    }

    [Fact]
    public async Task Microsoft_ShouldValidateIdTokenWithTidIssuerAndRequireXmsEdovOrEmailVerified()
    {
        using var rsa = RSA.Create(2048);
        var jwksJson = BuildJwksJson(rsa, "ms-kid-1");
        const string tid = "11111111-2222-3333-4444-555555555555";
        const string oid = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";

        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (
                url
                == "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration"
            )
            {
                return JsonResponse(
                    new
                    {
                        issuer = "https://login.microsoftonline.com/{tenantid}/v2.0",
                        jwks_uri = "https://login.microsoftonline.com/common/discovery/v2.0/keys",
                    }
                );
            }

            return url == "https://login.microsoftonline.com/common/discovery/v2.0/keys"
                ? RawJsonResponse(jwksJson)
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var httpClient = new HttpClient(handler);
        var sut = CreateSut(handler, httpClient);

        // 1. Valid ID token with xms_edov=true -> EmailVerified=true, ProviderId="{tid}:{oid}"
        var verifiedJwt = CreateSignedJwt(
            rsa,
            "ms-kid-1",
            $"https://login.microsoftonline.com/{tid}/v2.0",
            MicrosoftClientId,
            new Dictionary<string, object>
            {
                ["tid"] = tid,
                ["oid"] = oid,
                ["email"] = "player@contoso.com",
                ["xms_edov"] = true,
                ["given_name"] = "Player",
                ["family_name"] = "One",
            }
        );

        var verified = await sut.ValidateTokenAsync("microsoft", verifiedJwt);
        verified.Should().NotBeNull();
        verified!.Provider.Should().Be(AuthProvider.Microsoft);
        verified.ProviderId.Should().Be($"{tid}:{oid}");
        verified.Email.Should().Be("player@contoso.com");
        verified.EmailVerified.Should().BeTrue();
        httpClient.DefaultRequestHeaders.Authorization.Should().BeNull();

        // 2. nOAuth defense: token with mail/upn/preferred_username but NO xms_edov/email_verified
        var unverifiedUpnJwt = CreateSignedJwt(
            rsa,
            "ms-kid-1",
            $"https://login.microsoftonline.com/{tid}/v2.0",
            MicrosoftClientId,
            new Dictionary<string, object>
            {
                ["tid"] = tid,
                ["oid"] = oid,
                ["mail"] = "victim@other.org",
                ["upn"] = "victim@other.org",
                ["preferred_username"] = "victim@other.org",
            }
        );

        var unverified = await sut.ValidateTokenAsync("microsoft", unverifiedUpnJwt);
        unverified.Should().NotBeNull();
        unverified!.Email.Should().BeNull();
        unverified.EmailVerified.Should().BeFalse();

        // 3. Mismatched issuer vs tid must be rejected
        var wrongIssuerJwt = CreateSignedJwt(
            rsa,
            "ms-kid-1",
            "https://login.microsoftonline.com/99999999-9999-9999-9999-999999999999/v2.0",
            MicrosoftClientId,
            new Dictionary<string, object>
            {
                ["tid"] = tid,
                ["oid"] = oid,
                ["email"] = "player@contoso.com",
                ["xms_edov"] = true,
            }
        );
        (await sut.ValidateTokenAsync("microsoft", wrongIssuerJwt)).Should().BeNull();

        // 4. Opaque Graph access token must be rejected without touching shared Authorization header
        (await sut.ValidateTokenAsync("microsoft", "opaque-graph-access-token"))
            .Should()
            .BeNull();
        httpClient.DefaultRequestHeaders.Authorization.Should().BeNull();
    }

    [Fact]
    public async Task Facebook_ShouldEnforceDebugTokenAppIdAndNeverHardcodeEmailVerifiedTrue()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.StartsWith("https://graph.facebook.com/debug_token", StringComparison.Ordinal))
            {
                if (url.Contains("input_token=wrong-app-token", StringComparison.Ordinal))
                {
                    return JsonResponse(
                        new
                        {
                            data = new
                            {
                                app_id = "attacker-other-fb-app",
                                is_valid = true,
                                user_id = "fb-user-1",
                            },
                        }
                    );
                }

                return JsonResponse(
                    new
                    {
                        data = new
                        {
                            app_id = FacebookAppId,
                            is_valid = true,
                            user_id = "fb-user-1",
                        },
                    }
                );
            }

            if (url.StartsWith("https://graph.facebook.com/me", StringComparison.Ordinal))
            {
                return JsonResponse(
                    new
                    {
                        id = "fb-user-1",
                        email = "member@club.com",
                        first_name = "Sam",
                        last_name = "Coach",
                    }
                );
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = CreateSut(handler);

        // Token belonging to a different Facebook app must be rejected
        (await sut.ValidateTokenAsync("facebook", "wrong-app-token"))
            .Should()
            .BeNull();

        // Valid token for THIS Facebook app succeeds, but EmailVerified MUST be false
        var valid = await sut.ValidateTokenAsync("facebook", "valid-fb-token");
        valid.Should().NotBeNull();
        valid!.Provider.Should().Be(AuthProvider.Facebook);
        valid.ProviderId.Should().Be("fb-user-1");
        valid.Email.Should().Be("member@club.com");
        valid.EmailVerified.Should().BeFalse();
    }

    [Fact]
    public async Task Google_ShouldEnforceAudienceAndSafelyParseBooleanEmailVerified()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("id_token=wrong-aud", StringComparison.Ordinal))
            {
                return JsonResponse(
                    new
                    {
                        sub = "g-1",
                        aud = "other-google-client",
                        email = "a@b.com",
                        email_verified = "true",
                    }
                );
            }

            if (url.Contains("id_token=unverified-bool", StringComparison.Ordinal))
            {
                return JsonResponse(
                    new
                    {
                        sub = "g-2",
                        aud = GoogleClientId,
                        iss = "https://accounts.google.com",
                        email = "a@b.com",
                        email_verified = false,
                    }
                );
            }

            return JsonResponse(
                new
                {
                    sub = "g-3",
                    aud = GoogleClientId,
                    iss = "https://accounts.google.com",
                    email = "verified@b.com",
                    email_verified = "true",
                }
            );
        });

        var sut = CreateSut(handler);

        (await sut.ValidateTokenAsync("google", "wrong-aud")).Should().BeNull();

        var unverified = await sut.ValidateTokenAsync("google", "unverified-bool");
        unverified.Should().NotBeNull();
        unverified!.EmailVerified.Should().BeFalse();

        var verified = await sut.ValidateTokenAsync("google", "good-token");
        verified.Should().NotBeNull();
        verified!.ProviderId.Should().Be("g-3");
        verified.EmailVerified.Should().BeTrue();
    }

    private static ExternalAuthService CreateSut(
        HttpMessageHandler handler,
        HttpClient? client = null
    )
    {
        var settings = Microsoft.Extensions.Options.Options.Create(
            new ExternalAuthSettings
            {
                Apple = new AppleAuthSettings { ClientId = AppleClientId },
                Microsoft = new MicrosoftAuthSettings { ClientId = MicrosoftClientId },
                Facebook = new FacebookAuthSettings
                {
                    AppId = FacebookAppId,
                    AppSecret = FacebookAppSecret,
                },
                Google = new GoogleAuthSettings { ClientId = GoogleClientId },
            }
        );

        return new ExternalAuthService(
            client ?? new HttpClient(handler),
            settings,
            NullLogger<ExternalAuthService>.Instance
        );
    }

    private static string BuildJwksJson(RSA rsa, string kid)
    {
        var p = rsa.ExportParameters(includePrivateParameters: false);
        return JsonSerializer.Serialize(
            new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA",
                        use = "sig",
                        alg = "RS256",
                        kid,
                        n = Base64UrlEncoder.Encode(p.Modulus!),
                        e = Base64UrlEncoder.Encode(p.Exponent!),
                    },
                },
            }
        );
    }

    private static string CreateSignedJwt(
        RSA rsa,
        string kid,
        string issuer,
        string audience,
        IDictionary<string, object> claims
    )
    {
        var key = new RsaSecurityKey(rsa) { KeyId = kid };
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            Expires = DateTime.UtcNow.AddMinutes(10),
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private static HttpResponseMessage JsonResponse(object body) =>
        RawJsonResponse(JsonSerializer.Serialize(body));

    private static HttpResponseMessage RawJsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}

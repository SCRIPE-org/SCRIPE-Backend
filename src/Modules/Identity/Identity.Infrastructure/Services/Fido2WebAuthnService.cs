using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Lightweight WebAuthn/FIDO2 service handling challenge generation, attestation parsing,
/// and assertion signature verification for passkey ceremonies.
/// </summary>
public sealed partial class Fido2WebAuthnService : IWebAuthnService
{
    private readonly WebAuthnOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<Fido2WebAuthnService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="Fido2WebAuthnService"/> class.
    /// </summary>
    /// <param name="configuration">Application configuration containing the <c>WebAuthn</c> section.</param>
    /// <param name="httpContextAccessor">Accessor for the current HTTP request context.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    public Fido2WebAuthnService(
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<Fido2WebAuthnService> logger
    )
    {
        _options = new WebAuthnOptions();
        configuration.GetSection(WebAuthnOptions.SectionName).Bind(_options);
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    private string GetEffectiveRpId()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext != null)
        {
            var request = httpContext.Request;
            var origin = request.Headers["Origin"].ToString();
            if (string.IsNullOrEmpty(origin))
                origin = request.Headers["Referer"].ToString();

            if (
                !string.IsNullOrEmpty(origin)
                && (
                    origin.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                    || origin.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                    ? uri.Host
                    : "localhost";
            }
        }

        return _options.RpId;
    }

    /// <inheritdoc />
    public Task<(RegistrationOptionsDto Options, byte[] Challenge)> BeginRegistrationAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds
    )
    {
        var challenge = RandomNumberGenerator.GetBytes(32);

        var options = new RegistrationOptionsDto(
            RpId: GetEffectiveRpId(),
            RpName: _options.RpName,
            PubKeyCredParams:
            [
                new("public-key", -7),
                new("public-key", -257),
                new("public-key", -8),
            ],
            Timeout: _options.Timeout,
            Attestation: _options.Attestation,
            AuthenticatorSelection: new AuthenticatorSelection(
                ResidentKey: "preferred",
                UserVerification: _options.UserVerification,
                AuthenticatorAttachment: null
            )
        );

        return Task.FromResult((options, challenge));
    }

    /// <inheritdoc />
    public Task<(
        byte[] CredentialId,
        byte[] PublicKey,
        uint SignCount,
        bool IsDiscoverable
    )> CompleteRegistrationAsync(
        byte[] challenge,
        string attestationObjectBase64,
        string clientDataJsonBase64
    )
    {
        ValidateClientDataJson(clientDataJsonBase64, challenge, "webauthn.create");

        var attestationObjectBytes = DecodeBase64(attestationObjectBase64);
        if (attestationObjectBytes.Length == 0)
            throw new InvalidOperationException("AttestationObject is empty or invalid base64");

        var (authData, _) = ParseAttestationObject(attestationObjectBytes);
        var (rpIdHash, flags, signCount, credentialId, publicKey) = ParseAuthenticatorData(authData);

        var expectedRpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(GetEffectiveRpId()));
        if (!rpIdHash.SequenceEqual(expectedRpIdHash))
            throw new InvalidOperationException("RP ID hash mismatch");

        var userPresent = (flags & 0x01) != 0;
        var userVerified = (flags & 0x04) != 0;
        var attestedCredentialData = (flags & 0x40) != 0;

        if (!userPresent)
            throw new InvalidOperationException("User presence flag not set");
        if (!attestedCredentialData)
            throw new InvalidOperationException("Attested credential data flag not set");

        const bool isDiscoverable = true;

        _logger.LogInformation(
            "WebAuthn registration completed. CredentialId length: {Length}, SignCount: {SignCount}, UV: {UV}",
            credentialId.Length,
            signCount,
            userVerified
        );

        return Task.FromResult((credentialId, publicKey, signCount, isDiscoverable));
    }

    /// <inheritdoc />
    public Task<(AuthenticationOptionsDto Options, byte[] Challenge)> BeginAuthenticationAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials
    )
    {
        var challenge = RandomNumberGenerator.GetBytes(32);

        var options = new AuthenticationOptionsDto(
            RpId: GetEffectiveRpId(),
            Timeout: _options.Timeout,
            UserVerification: _options.UserVerification
        );

        return Task.FromResult((options, challenge));
    }
}

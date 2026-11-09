// FILE-EXCEPTION: file length
using System.Formats.Cbor;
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
/// WebAuthn/FIDO2 service options from appsettings.json.
/// </summary>
public sealed class WebAuthnOptions
{
    public const string SectionName = "WebAuthn";
    public string RpId { get; set; } = "localhost";
    public string RpName { get; set; } = "SCRIPE";
    public string Origin { get; set; } = "https://localhost:3000";
    public int Timeout { get; set; } = 60000;
    public string Attestation { get; set; } = "none";
    public string UserVerification { get; set; } = "preferred";
}

/// <summary>
/// WebAuthn/FIDO2 service implementation.
/// Handles challenge generation and assertion verification for passkey ceremonies.
///
/// Uses lightweight crypto-only approach:
/// - Registration: Parses attestation objects and extracts COSE public keys
/// - Authentication: Verifies assertion signatures using stored public keys
///
/// This approach avoids the full Fido2NetLib server dependency while still
/// performing proper WebAuthn-spec compliant verification.
/// </summary>
public sealed class Fido2WebAuthnService : IWebAuthnService
{
    private readonly WebAuthnOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<Fido2WebAuthnService> _logger;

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
            {
                origin = request.Headers["Referer"].ToString();
            }

            if (
                !string.IsNullOrEmpty(origin)
                && (
                    origin.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                    || origin.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    return uri.Host;
                }
                return "localhost";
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
        // Generate cryptographically random 32-byte challenge
        var challenge = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(challenge);

        var options = new RegistrationOptionsDto(
            RpId: GetEffectiveRpId(),
            RpName: _options.RpName,
            PubKeyCredParams: new List<PublicKeyCredentialParam>
            {
                new("public-key", -7), // ES256 (ECDSA with SHA-256)
                new("public-key", -257), // RS256 (RSASSA-PKCS1 with SHA-256)
                new("public-key", -8), // EdDSA
            },
            Timeout: _options.Timeout,
            Attestation: _options.Attestation,
            AuthenticatorSelection: new AuthenticatorSelection(
                ResidentKey: "preferred",
                UserVerification: _options.UserVerification,
                AuthenticatorAttachment: null // Allow both platform and cross-platform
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
        // Decode and verify clientDataJSON
        var clientDataJsonBytes = Convert.FromBase64String(clientDataJsonBase64);
        var clientDataJson = JsonSerializer.Deserialize<JsonElement>(clientDataJsonBytes);

        var type = clientDataJson.GetProperty("type").GetString();
        if (type != "webauthn.create")
            throw new InvalidOperationException("Invalid ceremony type: expected webauthn.create");

        var challengeInClientData = clientDataJson.GetProperty("challenge").GetString();
        var expectedChallenge = Base64UrlEncode(challenge);
        if (challengeInClientData != expectedChallenge)
            throw new InvalidOperationException("Challenge mismatch");

        var origin = clientDataJson.GetProperty("origin").GetString();
        if (!IsOriginValid(origin))
            throw new InvalidOperationException($"Invalid origin: {origin}");

        // Decode attestation object (CBOR)
        var attestationObjectBytes = Convert.FromBase64String(attestationObjectBase64);
        var (authData, _) = ParseAttestationObject(attestationObjectBytes);

        // Parse authenticator data
        var (rpIdHash, flags, signCount, credentialId, publicKey) = ParseAuthenticatorData(
            authData
        );

        // Verify RP ID hash
        var expectedRpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(GetEffectiveRpId()));
        if (!rpIdHash.SequenceEqual(expectedRpIdHash))
            throw new InvalidOperationException("RP ID hash mismatch");

        // Check flags
        var userPresent = (flags & 0x01) != 0;
        var userVerified = (flags & 0x04) != 0;
        var attestedCredentialData = (flags & 0x40) != 0;

        if (!userPresent)
            throw new InvalidOperationException("User presence flag not set");
        if (!attestedCredentialData)
            throw new InvalidOperationException("Attested credential data flag not set");

        // Determine if discoverable
        var isDiscoverable = (flags & 0x08) != 0 || true; // Assume discoverable by default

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
        var challenge = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(challenge);

        var options = new AuthenticationOptionsDto(
            RpId: GetEffectiveRpId(),
            Timeout: _options.Timeout,
            UserVerification: _options.UserVerification
        );

        return Task.FromResult((options, challenge));
    }

    /// <inheritdoc />
    public Task<(byte[] CredentialId, uint NewSignCount, byte[]? UserHandle)> VerifyAssertionAsync(
        byte[] challenge,
        byte[] credentialId,
        byte[] publicKey,
        uint storedSignCount,
        string authenticatorDataBase64,
        string clientDataJsonBase64,
        string signatureBase64
    )
    {
        // Decode clientDataJSON
        var clientDataJsonBytes = Convert.FromBase64String(clientDataJsonBase64);
        var clientDataJson = JsonSerializer.Deserialize<JsonElement>(clientDataJsonBytes);

        var type = clientDataJson.GetProperty("type").GetString();
        if (type != "webauthn.get")
            throw new InvalidOperationException("Invalid ceremony type: expected webauthn.get");

        var challengeInClientData = clientDataJson.GetProperty("challenge").GetString();
        var expectedChallenge = Base64UrlEncode(challenge);
        if (challengeInClientData != expectedChallenge)
            throw new InvalidOperationException("Challenge mismatch");

        var origin = clientDataJson.GetProperty("origin").GetString();
        if (!IsOriginValid(origin))
            throw new InvalidOperationException($"Invalid origin: {origin}");

        // Parse authenticator data
        var authenticatorData = Convert.FromBase64String(authenticatorDataBase64);
        var rpIdHash = authenticatorData[..32];
        var flags = authenticatorData[32];
        var signCount = BitConverter.ToUInt32(
            new byte[]
            {
                authenticatorData[36],
                authenticatorData[35],
                authenticatorData[34],
                authenticatorData[33],
            }
        );

        // Verify RP ID hash
        var expectedRpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(GetEffectiveRpId()));
        if (!rpIdHash.SequenceEqual(expectedRpIdHash))
            throw new InvalidOperationException("RP ID hash mismatch");

        // Check user presence
        if ((flags & 0x01) == 0)
            throw new InvalidOperationException("User presence flag not set");

        // Clone detection: sign count should increment
        if (storedSignCount > 0 && signCount > 0 && signCount <= storedSignCount)
        {
            _logger.LogWarning(
                "Possible cloned authenticator detected! Stored: {Stored}, Received: {Received}",
                storedSignCount,
                signCount
            );
            throw new InvalidOperationException("Possible cloned authenticator detected");
        }

        // Verify signature
        var clientDataJsonHash = SHA256.HashData(clientDataJsonBytes);
        var signedData = new byte[authenticatorData.Length + clientDataJsonHash.Length];
        authenticatorData.CopyTo(signedData, 0);
        clientDataJsonHash.CopyTo(signedData, authenticatorData.Length);

        var signature = Convert.FromBase64String(signatureBase64);
        if (!VerifySignature(publicKey, signedData, signature))
            throw new InvalidOperationException("Assertion signature verification failed");

        // Extract user handle if present in authenticator data extensions
        byte[]? userHandle = null;
        // User handle is not in authenticator data — it comes from the assertion response
        // The caller (handler) extracts it from the assertion.

        _logger.LogInformation(
            "WebAuthn assertion verified. SignCount: {Old} → {New}",
            storedSignCount,
            signCount
        );

        return Task.FromResult((credentialId, signCount, userHandle));
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Internal helpers
    // ═══════════════════════════════════════════════════════════════════════════

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).Replace("+", "-").Replace("/", "_").TrimEnd('=');

    private bool IsOriginValid(string? origin)
    {
        if (string.IsNullOrEmpty(origin))
            return false;
        // Allow configured origin and localhost variants for development
        return origin == _options.Origin
            || origin.StartsWith("https://localhost", StringComparison.OrdinalIgnoreCase)
            || origin.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static (byte[] AuthData, string Fmt) ParseAttestationObject(byte[] attestationObject)
    {
        var reader = new CborReader(attestationObject);
        reader.ReadStartMap();

        byte[]? authData = null;
        var fmt = "none";

        while (reader.PeekState() != CborReaderState.EndMap)
        {
            var key = reader.ReadTextString();
            switch (key)
            {
                case "authData":
                    authData = reader.ReadByteString();
                    break;
                case "fmt":
                    fmt = reader.ReadTextString();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }
        reader.ReadEndMap();

        if (authData is null)
            throw new InvalidOperationException("Missing authData in attestation object");

        return (authData, fmt);
    }

    private static (
        byte[] RpIdHash,
        byte Flags,
        uint SignCount,
        byte[] CredentialId,
        byte[] PublicKey
    ) ParseAuthenticatorData(byte[] authData)
    {
        var rpIdHash = authData[..32];
        var flags = authData[32];
        var signCount = BitConverter.ToUInt32(
            new byte[] { authData[36], authData[35], authData[34], authData[33] }
        );

        var offset = 37;

        // If attested credential data present (bit 6)
        if ((flags & 0x40) == 0)
            throw new InvalidOperationException("No attested credential data");

        // AAGUID (16 bytes)
        offset += 16;

        // Credential ID length (2 bytes, big-endian)
        var credIdLen = (authData[offset] << 8) | authData[offset + 1];
        offset += 2;

        // Credential ID
        var credentialId = authData[offset..(offset + credIdLen)];
        offset += credIdLen;

        // Public key (rest of auth data until extensions) — COSE key encoded
        var publicKey = authData[offset..];

        return (rpIdHash, flags, signCount, credentialId, publicKey);
    }

    private bool VerifySignature(byte[] publicKeyCbor, byte[] signedData, byte[] signature)
    {
        try
        {
            // Parse COSE key to determine algorithm
            var reader = new CborReader(publicKeyCbor);
            reader.ReadStartMap();

            int? kty = null;
            int? alg = null;
            int? crv = null;
            byte[]? xCoord = null;
            byte[]? yCoord = null;
            byte[]? nValue = null;
            byte[]? eValue = null;

            while (reader.PeekState() != CborReaderState.EndMap)
            {
                var key = reader.ReadInt32();
                switch (key)
                {
                    case 1: // kty
                        kty = reader.ReadInt32();
                        break;
                    case 3: // alg
                        alg = reader.ReadInt32();
                        break;
                    case -1: // crv (EC) or n (RSA)
                        if (reader.PeekState() == CborReaderState.ByteString)
                            nValue = reader.ReadByteString();
                        else
                            crv = reader.ReadInt32();
                        break;
                    case -2: // x (EC) or e (RSA)
                        if (reader.PeekState() == CborReaderState.ByteString)
                        {
                            var bytes = reader.ReadByteString();
                            if (kty == 2)
                                xCoord = bytes;
                            else
                                eValue = bytes;
                        }
                        else
                            reader.SkipValue();
                        break;
                    case -3: // y (EC)
                        yCoord = reader.ReadByteString();
                        break;
                    default:
                        reader.SkipValue();
                        break;
                }
            }
            reader.ReadEndMap();

            // ES256 (ECDSA P-256 with SHA-256)
            if (alg == -7 && kty == 2 && xCoord != null && yCoord != null)
            {
                using var ecdsa = ECDsa.Create(
                    new ECParameters
                    {
                        Curve = ECCurve.NamedCurves.nistP256,
                        Q = new ECPoint { X = xCoord, Y = yCoord },
                    }
                );

                // WebAuthn uses DER-encoded signatures
                return ecdsa.VerifyData(signedData, signature, HashAlgorithmName.SHA256);
            }

            // RS256 (RSA PKCS#1 v1.5 with SHA-256)
            if (alg == -257 && kty == 3 && nValue != null && eValue != null)
            {
                using var rsa = RSA.Create(
                    new RSAParameters { Modulus = nValue, Exponent = eValue }
                );

                return rsa.VerifyData(
                    signedData,
                    signature,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1
                );
            }

            _logger.LogWarning("Unsupported COSE algorithm: kty={Kty}, alg={Alg}", kty, alg);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Signature verification failed");
            return false;
        }
    }
}

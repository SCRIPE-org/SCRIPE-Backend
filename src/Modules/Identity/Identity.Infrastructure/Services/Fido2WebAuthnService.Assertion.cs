using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// WebAuthn assertion verification and origin/client-data validation for <see cref="Fido2WebAuthnService"/>.
/// </summary>
public sealed partial class Fido2WebAuthnService
{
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
        var clientDataJsonBytes = ValidateClientDataJson(
            clientDataJsonBase64,
            challenge,
            "webauthn.get"
        );

        var authenticatorData = DecodeBase64(authenticatorDataBase64);
        if (authenticatorData.Length < 37)
            throw new InvalidOperationException("Authenticator data is too short: expected at least 37 bytes");

        var rpIdHash = authenticatorData[..32];
        var flags = authenticatorData[32];
        var signCount = BitConverter.ToUInt32(
            [authenticatorData[36], authenticatorData[35], authenticatorData[34], authenticatorData[33]]
        );

        var expectedRpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(GetEffectiveRpId()));
        if (!rpIdHash.SequenceEqual(expectedRpIdHash))
            throw new InvalidOperationException("RP ID hash mismatch");

        if ((flags & 0x01) == 0)
            throw new InvalidOperationException("User presence flag not set");

        if (storedSignCount > 0 && signCount > 0 && signCount <= storedSignCount)
        {
            _logger.LogWarning(
                "Possible cloned authenticator detected! Stored: {Stored}, Received: {Received}",
                storedSignCount,
                signCount
            );
            throw new InvalidOperationException("Possible cloned authenticator detected");
        }

        var clientDataJsonHash = SHA256.HashData(clientDataJsonBytes);
        var signedData = new byte[authenticatorData.Length + clientDataJsonHash.Length];
        authenticatorData.CopyTo(signedData, 0);
        clientDataJsonHash.CopyTo(signedData, authenticatorData.Length);

        var signature = DecodeBase64(signatureBase64);
        if (signature.Length == 0)
            throw new InvalidOperationException("Assertion signature is empty or invalid base64");

        if (!VerifySignature(publicKey, signedData, signature))
            throw new InvalidOperationException("Assertion signature verification failed");

        byte[]? userHandle = null;

        _logger.LogInformation(
            "WebAuthn assertion verified. SignCount: {Old} -> {New}",
            storedSignCount,
            signCount
        );

        return Task.FromResult((credentialId, signCount, userHandle));
    }

    private byte[] ValidateClientDataJson(
        string clientDataJsonBase64,
        byte[] challenge,
        string expectedType
    )
    {
        var clientDataJsonBytes = DecodeBase64(clientDataJsonBase64);
        if (clientDataJsonBytes.Length == 0)
            throw new InvalidOperationException("ClientDataJson is empty or invalid base64");

        var clientDataJson = JsonSerializer.Deserialize<JsonElement>(clientDataJsonBytes);

        if (!clientDataJson.TryGetProperty("type", out var typeProp) || typeProp.GetString() != expectedType)
            throw new InvalidOperationException($"Invalid ceremony type: expected {expectedType}");

        var expectedChallenge = Base64UrlEncode(challenge);
        if (!clientDataJson.TryGetProperty("challenge", out var challengeProp) || challengeProp.GetString() != expectedChallenge)
            throw new InvalidOperationException("Challenge mismatch");

        if (!clientDataJson.TryGetProperty("origin", out var originProp) || !IsOriginValid(originProp.GetString()))
            throw new InvalidOperationException($"Invalid origin: {originProp.GetString()}");

        return clientDataJsonBytes;
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).Replace("+", "-").Replace("/", "_").TrimEnd('=');

    private static byte[] DecodeBase64(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return [];

        try
        {
            var s = input.Trim().Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2:
                    s += "==";
                    break;
                case 3:
                    s += "=";
                    break;
            }

            return Convert.FromBase64String(s);
        }
        catch (FormatException)
        {
            return [];
        }
    }

    private bool IsOriginValid(string? origin)
    {
        if (string.IsNullOrEmpty(origin))
            return false;

        if (string.Equals(origin, _options.Origin, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            return false;

        var host = originUri.Host;
        if (
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        var reqHost = _httpContextAccessor.HttpContext?.Request.Host.Value;
        return !string.IsNullOrEmpty(reqHost)
            && string.Equals(originUri.Authority, reqHost, StringComparison.OrdinalIgnoreCase);
    }
}

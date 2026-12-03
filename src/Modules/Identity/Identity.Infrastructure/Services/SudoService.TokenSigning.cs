using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Identity.Application.Commands.Passkey;

namespace Identity.Infrastructure.Services;

/// <summary>
/// HMAC-SHA256 Sudo ticket signing and constant-time signature verification for <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    private string SignTicket(SudoTicketPayload payload)
    {
        var payloadJson = JsonSerializer.SerializeToUtf8Bytes(payload);
        var payloadB64 = WebAuthnChallengeHelper.ToBase64Url(payloadJson);
        var headerAndPayload = $"v1.{payloadB64}";
        using var hmac = new HMACSHA256(_signingKey);
        var sigBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(headerAndPayload));
        var sigB64 = WebAuthnChallengeHelper.ToBase64Url(sigBytes);
        return $"{headerAndPayload}.{sigB64}";
    }

    private bool TryVerifyTokenSignature(string rawToken, out SudoTicketPayload? payload)
    {
        payload = null;
        var parts = rawToken.Split('.');
        if (parts.Length != 3 || !string.Equals(parts[0], "v1", StringComparison.Ordinal))
        {
            return false;
        }

        var providedSig = WebAuthnChallengeHelper.FromBase64Url(parts[2]);
        if (providedSig.Length != 32)
        {
            return false;
        }

        var headerAndPayloadBytes = Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}");
        using var hmac = new HMACSHA256(_signingKey);
        var expectedSig = hmac.ComputeHash(headerAndPayloadBytes);
        if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
        {
            return false;
        }

        var payloadBytes = WebAuthnChallengeHelper.FromBase64Url(parts[1]);
        if (payloadBytes.Length == 0)
        {
            return false;
        }

        try
        {
            var decoded = JsonSerializer.Deserialize<SudoTicketPayload>(payloadBytes);
            if (decoded is null || string.IsNullOrWhiteSpace(decoded.TicketJti))
            {
                return false;
            }

            payload = decoded;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

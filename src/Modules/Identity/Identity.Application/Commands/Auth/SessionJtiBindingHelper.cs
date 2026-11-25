using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Extracts the JWT <c>jti</c> claim and binds issued refresh-token sessions to their active
/// access-token identifiers so single-session revocation can isolate individual devices.
/// </summary>
public static class SessionJtiBindingHelper
{
    /// <summary>
    /// Reads the <c>jti</c> claim from a serialized JWT access token without modifying its contents.
    /// </summary>
    public static string? TryExtractJti(string? accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        var firstDot = accessToken.IndexOf('.');
        if (firstDot <= 0)
            return null;

        var secondDot = accessToken.IndexOf('.', firstDot + 1);
        if (secondDot <= firstDot + 1)
            return null;

        var payloadSegment = accessToken[(firstDot + 1)..secondDot];
        try
        {
            var padded = payloadSegment.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2:
                    padded += "==";
                    break;
                case 3:
                    padded += "=";
                    break;
            }

            var bytes = Convert.FromBase64String(padded);
            using var doc = JsonDocument.Parse(bytes);
            if (
                doc.RootElement.TryGetProperty("jti", out var jtiProp)
                && jtiProp.ValueKind == JsonValueKind.String
            )
            {
                var jti = jtiProp.GetString();
                return string.IsNullOrWhiteSpace(jti) ? null : jti;
            }
        }
        catch
        {
            // Non-JWT stubs in unit tests are ignored safely.
        }

        return null;
    }

    /// <summary>
    /// Associates a refresh-token identifier with the access token's <c>jti</c> claim in cache.
    /// </summary>
    public static async Task TryBindAsync(
        IAccountRevocationCache? revocationCache,
        Guid refreshTokenId,
        string? accessToken,
        TimeSpan accessTokenLifetime,
        CancellationToken ct
    )
    {
        if (revocationCache is null || refreshTokenId == Guid.Empty)
            return;

        var jti = TryExtractJti(accessToken);
        if (!string.IsNullOrWhiteSpace(jti))
        {
            await revocationCache.BindSessionJtiAsync(refreshTokenId, jti, accessTokenLifetime, ct);
        }
    }
}

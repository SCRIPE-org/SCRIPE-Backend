using System.Text.Json;
using Identity.Application.Commands.Passkey;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Lightweight JWT subject-claim extraction helpers for <see cref="RedeemExternalAuthHandoffCommandHandler"/>.
/// </summary>
public sealed partial class RedeemExternalAuthHandoffCommandHandler
{
    private static Guid? TryExtractSubjectGuid(string? jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
            return null;

        var parts = jwt.Split('.');
        if (parts.Length < 2)
            return null;

        try
        {
            var payloadBytes = WebAuthnChallengeHelper.FromBase64Url(parts[1]);
            if (payloadBytes.Length == 0)
                return null;

            using var doc = JsonDocument.Parse(payloadBytes);
            if (
                doc.RootElement.TryGetProperty("sub", out var subProp)
                && subProp.ValueKind == JsonValueKind.String
                && Guid.TryParse(subProp.GetString(), out var guid)
            )
            {
                return guid;
            }
        }
        catch (JsonException) { }

        return null;
    }
}

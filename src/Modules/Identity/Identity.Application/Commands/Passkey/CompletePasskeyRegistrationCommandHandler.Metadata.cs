using System.Text.Json;
using Identity.Application.Services;

namespace Identity.Application.Commands.Passkey;

public sealed partial class CompletePasskeyRegistrationHandler
{
    private string L(string key, string fallback) =>
        IdentityLocalizationFallback.Get(_l, key, fallback);

    private async Task<bool> CredentialExistsAnyEncodingAsync(
        byte[] credentialId,
        CancellationToken ct
    )
    {
        var b64Url = WebAuthnChallengeHelper.ToBase64Url(credentialId);
        var stdBase64 = Convert.ToBase64String(credentialId);
        if (await _passkeyRepository.CredentialExistsAsync(b64Url, ct))
            return true;

        return !string.Equals(b64Url, stdBase64, StringComparison.Ordinal)
            && await _passkeyRepository.CredentialExistsAsync(stdBase64, ct);
    }

    private static (string AttachmentMode, string? RpId) ResolveCeremonyMetadataFromOptionsJson(
        string optionsJson
    )
    {
        var attachmentMode = "hybrid";
        string? rpId = null;
        try
        {
            using var doc = JsonDocument.Parse(optionsJson);
            if (
                doc.RootElement.TryGetProperty("authenticatorSelection", out var sel)
                && sel.TryGetProperty("authenticatorAttachment", out var att)
                && att.ValueKind == JsonValueKind.String
                && att.GetString()?.Trim().ToLowerInvariant()
                    is ("platform" or "cross-platform")
                        and var mode
            )
            {
                attachmentMode = mode;
            }

            if (
                doc.RootElement.TryGetProperty("rp", out var rp)
                && rp.TryGetProperty("id", out var idProp)
                && idProp.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(idProp.GetString())
            )
            {
                rpId = idProp.GetString()!.Trim().ToLowerInvariant();
            }
        }
        catch (JsonException) { }

        return (attachmentMode, rpId);
    }
}

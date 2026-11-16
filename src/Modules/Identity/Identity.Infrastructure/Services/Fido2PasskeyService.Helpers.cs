using System.Formats.Cbor;
using Fido2NetLib.Objects;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Attachment mode, transport, preference, and CBOR attestation extraction helpers for <see cref="Fido2PasskeyService"/>.
/// </summary>
public sealed partial class Fido2PasskeyService
{
    private static (
        AuthenticatorAttachment? Attachment,
        ResidentKeyRequirement ResidentKey,
        bool RequireResidentKey,
        string CanonicalMode
    ) ResolveAttachmentMode(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
            return (null, ResidentKeyRequirement.Required, true, "hybrid");

        var normalized = mode.Trim().ToLowerInvariant().Replace('_', '-');
        return normalized switch
        {
            "platform" => (
                AuthenticatorAttachment.Platform,
                ResidentKeyRequirement.Required,
                true,
                "platform"
            ),
            "hybrid" => (
                null,
                ResidentKeyRequirement.Required,
                true,
                "hybrid"
            ),
            "cross-platform" => (
                AuthenticatorAttachment.CrossPlatform,
                ResidentKeyRequirement.Preferred,
                false,
                "cross-platform"
            ),
            _ => throw new ArgumentException(
                $"Unsupported passkey attachment mode '{mode}'. Supported values: platform, hybrid, cross-platform.",
                nameof(mode)
            ),
        };
    }

    private static AuthenticatorTransport[]? ParseTransports(IEnumerable<string>? transports)
    {
        if (transports is null)
            return null;

        var parsed = new List<AuthenticatorTransport>();
        foreach (var raw in transports)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var normalized = raw.Trim().ToLowerInvariant();
            if (normalized is "smart-card" or "smartcard")
            {
                parsed.Add(AuthenticatorTransport.SmartCard);
                continue;
            }

            if (Enum.TryParse<AuthenticatorTransport>(normalized, ignoreCase: true, out var value))
                parsed.Add(value);
        }

        return parsed.Count > 0 ? parsed.Distinct().ToArray() : null;
    }

    private static IReadOnlyList<string> FormatTransports(
        AuthenticatorTransport[]? verifiedTransports,
        IReadOnlyList<string>? clientTransports
    )
    {
        var results = new List<string>();
        if (verifiedTransports is not null)
        {
            foreach (var transport in verifiedTransports)
            {
                results.Add(
                    transport == AuthenticatorTransport.SmartCard
                        ? "smart-card"
                        : transport.ToString().ToLowerInvariant()
                );
            }
        }

        if (clientTransports is not null)
        {
            foreach (var raw in clientTransports)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                    results.Add(raw.Trim().ToLowerInvariant());
            }
        }

        return results.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static AttestationConveyancePreference ParseAttestationPreference(string? attestation) =>
        attestation?.Trim().ToLowerInvariant() switch
        {
            "direct" => AttestationConveyancePreference.Direct,
            "indirect" => AttestationConveyancePreference.Indirect,
            "enterprise" => AttestationConveyancePreference.Enterprise,
            _ => AttestationConveyancePreference.None,
        };

    private static UserVerificationRequirement ParseUserVerification(string? uv) =>
        uv?.Trim().ToLowerInvariant() switch
        {
            "required" => UserVerificationRequirement.Required,
            "discouraged" => UserVerificationRequirement.Discouraged,
            _ => UserVerificationRequirement.Preferred,
        };

    private static byte[] ExtractCredentialIdFromAttestationObject(byte[] attestationObject)
    {
        if (attestationObject.Length == 0)
            throw new InvalidOperationException("Attestation object cannot be empty.");

        var reader = new CborReader(attestationObject, CborConformanceMode.Lax);
        var mapCount = reader.ReadStartMap();
        byte[]? authDataBytes = null;

        for (var i = 0; mapCount is null ? reader.PeekState() != CborReaderState.EndMap : i < mapCount; i++)
        {
            var key = reader.ReadTextString();
            if (string.Equals(key, "authData", StringComparison.Ordinal))
            {
                authDataBytes = reader.ReadByteString();
                break;
            }

            reader.SkipValue();
        }

        if (authDataBytes is null || authDataBytes.Length == 0)
            throw new InvalidOperationException("Attestation object does not contain authData.");

        var parsed = AuthenticatorData.Parse(authDataBytes);
        if (
            parsed.AttestedCredentialData?.CredentialId is null
            || parsed.AttestedCredentialData.CredentialId.Length == 0
        )
        {
            throw new InvalidOperationException(
                "Attestation object authData does not include attested credential data."
            );
        }

        return parsed.AttestedCredentialData.CredentialId;
    }
}

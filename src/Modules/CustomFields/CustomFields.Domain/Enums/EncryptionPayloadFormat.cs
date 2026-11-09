namespace CustomFields.Domain.Enums;

/// <summary>
/// Detected wire framing format of a stored custom field value.
/// </summary>
public enum EncryptionPayloadFormat
{
    /// <summary>Unencrypted legacy plaintext string.</summary>
    Plaintext = 0,

    /// <summary>Legacy text-prefixed AES-GCM envelope ($enc:gcm:v1$).</summary>
    LegacyV1Text = 1,

    /// <summary>Modern self-describing binary magic frame v2 (0x02 || KeyId || TenantVer || Nonce || Tag || Ciphertext).</summary>
    EnvelopeV2Binary = 2,
}

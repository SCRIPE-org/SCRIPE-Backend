namespace CustomFields.Domain.Enums;

/// <summary>
/// Cryptographic key management backend provider type.
/// </summary>
public enum KeyManagementProviderType
{
    /// <summary>Local in-app hardware-accelerated AES-256-GCM + HKDF with environment/configuration keyring.</summary>
    Local = 0,

    /// <summary>AWS Key Management Service (KMS) HSM-backed envelope encryption.</summary>
    AwsKms = 1,

    /// <summary>Azure Key Vault managed HSM envelope encryption.</summary>
    AzureKeyVault = 2,

    /// <summary>HashiCorp Vault Transit Secrets Engine.</summary>
    HashiCorpVault = 3,
}

using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Tenant-level cryptographic key metadata for field-level envelope encryption.
/// Manages tenant BYOK secret lifecycle, key versioning, and provider configuration.
/// </summary>
public class CustomFieldTenantEncryptionKey : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Tenant commercial and security boundary identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Unique human-readable slug/code identifying the tenant (used as HKDF salt).</summary>
    public string TenantCode { get; set; } = string.Empty;

    /// <summary>Current active tenant key version used for new writes (1..65535).</summary>
    public int ActiveVersion { get; set; } = 1;

    /// <summary>Encrypted tenant secret wrapped by the platform master key (null if using platform default derivation).</summary>
    [AuditRedacted]
    public string? EncryptedTenantSecret { get; set; }

    /// <summary>Current operational status of this tenant key.</summary>
    public EncryptionKeyStatus Status { get; set; } = EncryptionKeyStatus.Active;

    /// <summary>Cryptographic key management provider type.</summary>
    public KeyManagementProviderType ProviderType { get; set; } = KeyManagementProviderType.Local;

    /// <summary>External KMS Key ARN or Vault Key URI if using cloud provider.</summary>
    public string? ExternalKeyArn { get; set; }

    /// <summary>Timestamp of last successful key rotation.</summary>
    public DateTime? LastRotatedAt { get; set; }

    /// <summary>Actor identifier who triggered the last rotation.</summary>
    public string? LastRotatedBy { get; set; }

    /// <summary>Concurrency control token for optimistic locking.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
}

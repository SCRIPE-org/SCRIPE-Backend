namespace CustomFields.Domain.Enums;

/// <summary>
/// Status lifecycle of a tenant cryptographic encryption key.
/// </summary>
public enum EncryptionKeyStatus
{
    /// <summary>Active key used for encrypting all new sensitive write operations.</summary>
    Active = 0,

    /// <summary>Archived key kept enabled for decrypting historical ciphertext during background rewrap.</summary>
    Draining = 1,

    /// <summary>Revoked and decommissioned key. Any decryption attempt is rejected permanently.</summary>
    Revoked = 2,
}

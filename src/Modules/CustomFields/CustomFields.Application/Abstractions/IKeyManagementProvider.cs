using CustomFields.Domain.Enums;

namespace CustomFields.Application.Abstractions;

/// <summary>
/// Strategy provider for cryptographic master key retrieval and Keyring management.
/// Supports local hardware-accelerated CPU Keyring as well as external cloud HSM providers.
/// </summary>
public interface IKeyManagementProvider
{
    /// <summary>Cryptographic provider type.</summary>
    KeyManagementProviderType ProviderType { get; }

    /// <summary>Retrieves raw 256-bit symmetric key bytes for a given platform key ID.</summary>
    byte[] GetMasterKey(int keyId);

    /// <summary>Returns the current active platform key ID used for all new encryption operations.</summary>
    int GetActiveKeyId();

    /// <summary>Returns the minimum allowable key version for decryption (revocation cutoff).</summary>
    int GetMinDecryptionVersion();

    /// <summary>Returns catalog of all registered platform keys (KeyId -> Label/Identifier).</summary>
    IReadOnlyDictionary<int, string> GetKeyCatalog();
}

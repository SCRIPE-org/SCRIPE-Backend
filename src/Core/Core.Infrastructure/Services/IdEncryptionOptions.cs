namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration options for ID encryption.
/// Values are loaded from <c>IdEncryption</c> in appsettings, user secrets, or environment variables.
/// </summary>
public class IdEncryptionOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "IdEncryption";

    /// <summary>
    /// Primary symmetric key used for AES-GCM ID encryption. Override with <c>IdEncryption__Key</c>.
    /// </summary>
    public string Key { get; set; } = "your-32-character-secret-key-here!";

    /// <summary>
    /// Operational name for the active key. Override with <c>IdEncryption__KeyName</c>.
    /// </summary>
    public string KeyName { get; set; } = "default";

    /// <summary>
    /// Minimum configured key length. AES-GCM uses the first 32 UTF-8 bytes as the AES-256 key.
    /// Override with <c>IdEncryption__MinimumKeyLength</c>.
    /// </summary>
    public int MinimumKeyLength { get; set; } = 32;

    /// <summary>
    /// Reject known placeholder key fragments when the host environment is Production.
    /// Override with <c>IdEncryption__RejectPlaceholderKeysInProduction</c>.
    /// </summary>
    public bool RejectPlaceholderKeysInProduction { get; set; } = true;

    /// <summary>
    /// Allows decrypting legacy plaintext string values when they are not valid encrypted payloads.
    /// Defaults fail-closed to <see langword="false"/>; override explicitly with <c>IdEncryption__AllowLegacyPlaintextStringFallback</c>.
    /// </summary>
    public bool AllowLegacyPlaintextStringFallback { get; set; } = false;

    /// <summary>
    /// Allows <c>EncryptedGuidModelBinder</c> to accept raw unencrypted GUID strings on route/query
    /// parameters decorated with <c>[ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]</c>.
    /// Defaults fail-closed to <see langword="false"/>; override explicitly with
    /// <c>IdEncryption__AllowPlaintextGuidRouteFallback</c>.
    /// </summary>
    public bool AllowPlaintextGuidRouteFallback { get; set; } = false;
}

namespace Core.Application.Settings;

/// <summary>
/// Configuration settings for ASP.NET Core Data Protection key-ring persistence and encryption.
/// </summary>
public sealed class DataProtectionSettings
{
    public const string SectionName = "DataProtection";

    /// <summary>
    /// Logical application discriminator isolating protected payloads across services.
    /// </summary>
    public string ApplicationName { get; set; } = "SCRIPE.Identity";

    /// <summary>
    /// Primary symmetric key material used to derive the AES-256-GCM key-ring encryption key.
    /// Falls back to IdEncryption:Key when omitted.
    /// </summary>
    public string? EncryptionKey { get; set; }

    /// <summary>
    /// Optional rotated previous encryption keys retained solely for decrypting existing key-ring entries.
    /// </summary>
    public string[] PreviousEncryptionKeys { get; set; } = [];

    /// <summary>
    /// Redis list key suffix (prefixed by Cache:InstanceName) storing encrypted XML key-ring entries.
    /// </summary>
    public string RedisKey { get; set; } = "dataprotection:keys";

    /// <summary>
    /// Optional filesystem directory fallback for single-node key persistence when Redis is disabled.
    /// </summary>
    public string? KeyDirectory { get; set; }

    /// <summary>
    /// Default lifetime in days for newly generated ASP.NET Core Data Protection keys.
    /// </summary>
    public int DefaultKeyLifetimeDays { get; set; } = 90;
}

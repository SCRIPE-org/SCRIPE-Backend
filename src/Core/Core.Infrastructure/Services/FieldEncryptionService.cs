using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration for field-level encryption.
/// Separate from IdEncryption — different key, different rotation schedule.
/// </summary>
public class FieldEncryptionOptions
{
    public const string SectionName = "FieldEncryption";

    /// <summary>
    /// Primary encryption key (at least 32 characters).
    /// Used for new encryptions.
    /// </summary>
    public string Key { get; set; } = "change-this-field-encryption-key!";

    /// <summary>
    /// Previous key for dual-key rotation. Null when no rotation in progress.
    /// During rotation, decryption tries PrimaryKey first, then PreviousKey.
    /// </summary>
    public string? PreviousKey { get; set; }

    /// <summary>
    /// Rotation schedule in days. Default: 90 days.
    /// </summary>
    public int RotationIntervalDays { get; set; } = 90;

    /// <summary>
    /// Alert threshold in days before rotation is due. Default: 14 days.
    /// </summary>
    public int RotationAlertDays { get; set; } = 14;
}

/// <summary>
/// Dual-mode AES-256 field encryption service.
///
/// Deterministic mode: HMAC-SHA256 key derivation + AES-ECB (no nonce → same output).
///   - Wire format: [DE][Ciphertext]  (prefix "DE" = Deterministic Encrypted)
///   - Used for exact-match searchable fields (Email, PhoneNumber)
///
/// Random mode: AES-GCM with random nonce (different output each time).
///   - Wire format: [RE][Nonce 12B][Tag 16B][Ciphertext]  (prefix "RE" = Random Encrypted)
///   - Used for never-searched PII (NationalId, BirthDate)
///
/// Both modes use the primary key. During rotation, decryption tries primary then previous.
/// </summary>
public sealed class FieldEncryptionService : IFieldEncryptionService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const string DeterministicPrefix = "DE:";
    private const string RandomPrefix = "RE:";

    private readonly byte[] _primaryKey;
    private readonly byte[] _deterministicKey;
    private readonly byte[]? _previousKey;
    private readonly byte[]? _previousDeterministicKey;

    public FieldEncryptionService(IOptions<FieldEncryptionOptions> options)
    {
        var keyString = options.Value.Key;
        if (string.IsNullOrWhiteSpace(keyString) || keyString.Length < 32)
            throw new InvalidOperationException(
                $"FieldEncryption:Key must be at least 32 characters. Current length: {keyString?.Length ?? 0}. "
                + "Set a strong key in appsettings.json or the FieldEncryption__Key environment variable."
            );

        _primaryKey = Encoding.UTF8.GetBytes(keyString[..32]);
        _deterministicKey = DeriveDeterministicKey(_primaryKey);

        // Setup previous key for dual-key rotation
        var previousKeyString = options.Value.PreviousKey;
        if (!string.IsNullOrWhiteSpace(previousKeyString) && previousKeyString.Length >= 32)
        {
            _previousKey = Encoding.UTF8.GetBytes(previousKeyString[..32]);
            _previousDeterministicKey = DeriveDeterministicKey(_previousKey);
        }
    }

    // ═══════════════════════════════════════════
    //  DETERMINISTIC MODE (searchable exact match)
    // ═══════════════════════════════════════════

    public string EncryptDeterministic(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = EncryptDeterministicBytes(plainBytes, _deterministicKey);
        return DeterministicPrefix + ToUrlSafeBase64(cipherBytes);
    }

    public string DecryptDeterministic(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;
        if (!cipherText.StartsWith(DeterministicPrefix)) return cipherText; // Legacy unencrypted

        var payload = cipherText[DeterministicPrefix.Length..];
        var cipherBytes = FromUrlSafeBase64(payload);

        // Try primary key first
        var result = TryDecryptDeterministicBytes(cipherBytes, _deterministicKey);
        if (result != null) return Encoding.UTF8.GetString(result);

        // Try previous key (dual-key rotation in progress)
        if (_previousDeterministicKey != null)
        {
            result = TryDecryptDeterministicBytes(cipherBytes, _previousDeterministicKey);
            if (result != null) return Encoding.UTF8.GetString(result);
        }

        throw new CryptographicException("Failed to decrypt deterministic field with any available key.");
    }

    public string? TryDecryptDeterministic(string cipherText)
    {
        try { return DecryptDeterministic(cipherText); }
        catch { return null; }
    }

    // ═══════════════════════════════════════════
    //  RANDOM MODE (maximum security, not searchable)
    // ═══════════════════════════════════════════

    public string EncryptRandom(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = EncryptRandomBytes(plainBytes, _primaryKey);
        return RandomPrefix + ToUrlSafeBase64(cipherBytes);
    }

    public string DecryptRandom(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;
        if (!cipherText.StartsWith(RandomPrefix)) return cipherText; // Legacy unencrypted

        var payload = cipherText[RandomPrefix.Length..];
        var cipherBytes = FromUrlSafeBase64(payload);

        // Try primary key first
        var result = TryDecryptRandomBytes(cipherBytes, _primaryKey);
        if (result != null) return Encoding.UTF8.GetString(result);

        // Try previous key (dual-key rotation in progress)
        if (_previousKey != null)
        {
            result = TryDecryptRandomBytes(cipherBytes, _previousKey);
            if (result != null) return Encoding.UTF8.GetString(result);
        }

        throw new CryptographicException("Failed to decrypt random field with any available key.");
    }

    public string? TryDecryptRandom(string cipherText)
    {
        try { return DecryptRandom(cipherText); }
        catch { return null; }
    }

    // ═══════════════════════════════════════════
    //  INTERNALS
    // ═══════════════════════════════════════════

    /// <summary>
    /// Derives a separate key for deterministic encryption using HMAC-SHA256.
    /// This ensures the deterministic key is different from the random key.
    /// </summary>
    private static byte[] DeriveDeterministicKey(byte[] masterKey)
    {
        using var hmac = new HMACSHA256(masterKey);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes("nexora-deterministic-field-encryption"))[..32];
    }

    /// <summary>
    /// Deterministic encryption using AES-CBC with a fixed IV derived from the plaintext.
    /// Same plaintext + same key → same ciphertext (enables exact-match queries).
    /// IV = HMAC-SHA256(key, plaintext)[..16] — deterministic but unpredictable.
    /// </summary>
    private static byte[] EncryptDeterministicBytes(byte[] plainBytes, byte[] key)
    {
        // Derive deterministic IV from plaintext
        using var hmac = new HMACSHA256(key);
        var iv = hmac.ComputeHash(plainBytes)[..16];

        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var ciphertext = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        // Wire format: [IV 16B][Ciphertext]
        var result = new byte[16 + ciphertext.Length];
        Buffer.BlockCopy(iv, 0, result, 0, 16);
        Buffer.BlockCopy(ciphertext, 0, result, 16, ciphertext.Length);
        return result;
    }

    private static byte[]? TryDecryptDeterministicBytes(byte[] combined, byte[] key)
    {
        try
        {
            if (combined.Length < 17) return null; // At least IV + 1 block

            var iv = new byte[16];
            Buffer.BlockCopy(combined, 0, iv, 0, 16);

            var ciphertext = new byte[combined.Length - 16];
            Buffer.BlockCopy(combined, 16, ciphertext, 0, ciphertext.Length);

            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Random encryption using AES-GCM with a random nonce.
    /// Same plaintext → different ciphertext each time (maximum security).
    /// </summary>
    private static byte[] EncryptRandomBytes(byte[] plainBytes, byte[] key)
    {
        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        var ciphertext = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aesGcm = new AesGcm(key, TagSize);
        aesGcm.Encrypt(nonce, plainBytes, ciphertext, tag);

        // Wire format: [Nonce 12B][Tag 16B][Ciphertext]
        var result = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, result, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, result, NonceSize + TagSize, ciphertext.Length);
        return result;
    }

    private static byte[]? TryDecryptRandomBytes(byte[] combined, byte[] key)
    {
        try
        {
            if (combined.Length < NonceSize + TagSize) return null;

            var nonce = new byte[NonceSize];
            var tag = new byte[TagSize];
            Buffer.BlockCopy(combined, 0, nonce, 0, NonceSize);
            Buffer.BlockCopy(combined, NonceSize, tag, 0, TagSize);

            var ciphertextLength = combined.Length - NonceSize - TagSize;
            var ciphertext = new byte[ciphertextLength];
            Buffer.BlockCopy(combined, NonceSize + TagSize, ciphertext, 0, ciphertextLength);

            var plaintext = new byte[ciphertextLength];
            using var aesGcm = new AesGcm(key, TagSize);
            aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }
        catch
        {
            return null;
        }
    }

    private static string ToUrlSafeBase64(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] FromUrlSafeBase64(string base64)
    {
        var s = base64.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }
        return Convert.FromBase64String(s);
    }
}

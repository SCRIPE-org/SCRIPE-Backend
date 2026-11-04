using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration options for ID encryption.
/// Values are loaded from <c>IdEncryption</c> in appsettings, user secrets, or environment variables.
/// </summary>
public class IdEncryptionOptions
{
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
    /// Override with <c>IdEncryption__AllowLegacyPlaintextStringFallback</c>.
    /// </summary>
    public bool AllowLegacyPlaintextStringFallback { get; set; } = true;
}

/// <summary>
/// AES-GCM authenticated encryption service for IDs.
/// Encrypts Guid and int IDs to URL-safe base64 strings.
///
/// Uses AES-GCM (Galois/Counter Mode) which provides both confidentiality
/// and integrity — immune to padding oracle attacks unlike AES-CBC.
///
/// Wire format: [Nonce 12B][Tag 16B][Ciphertext]
/// </summary>
public sealed class IdEncryptionService : IIdEncryptionService
{
    private const int NonceSize = 12; // AES-GCM standard nonce size
    private const int TagSize = 16; // AES-GCM standard tag size
    private static readonly string[] PlaceholderKeyFragments =
    [
        "change-this",
        "your-32-character-secret-key-here"
    ];

    private readonly byte[] _key;
    private readonly IdEncryptionOptions _options;

    /// <summary>
    /// Creates an ID encryption service using the configured symmetric key and environment-specific safety checks.
    /// </summary>
    /// <param name="options">ID encryption options loaded from configuration.</param>
    /// <param name="environment">Optional host environment used to enforce production key safety.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the configured key is missing, too short, or uses a known placeholder in Production.
    /// </exception>
    public IdEncryptionService(IOptions<IdEncryptionOptions> options, IHostEnvironment? environment = null)
    {
        // S0.4: Reject weak keys at startup — no silent padding
        _options = options.Value;
        var keyString = _options.Key;
        var minimumKeyLength = Math.Max(32, _options.MinimumKeyLength);
        if (string.IsNullOrWhiteSpace(keyString) || keyString.Length < minimumKeyLength)
            throw new InvalidOperationException(
                $"IdEncryption:Key '{_options.KeyName}' must be at least {minimumKeyLength} characters. Current length: {keyString?.Length ?? 0}. "
                    + "Set a strong key in appsettings.Secrets.json or the IdEncryption__Key environment variable."
            );

        if (_options.RejectPlaceholderKeysInProduction && environment?.IsProduction() == true && PlaceholderKeyFragments.Any(fragment =>
                keyString.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"IdEncryption:Key '{_options.KeyName}' contains a known production-placeholder value. "
                    + "Set a strong key in appsettings.Secrets.json, user secrets, environment variables, or a vault."
            );
        }

        _key = Encoding.UTF8.GetBytes(keyString[..32]);
    }

    /// <summary>
    /// Encrypts a required <see cref="Guid"/> into a URL-safe authenticated ciphertext.
    /// </summary>
    /// <param name="id">The raw database identifier.</param>
    /// <returns>A URL-safe encrypted identifier for API transit.</returns>
    public string Encrypt(Guid id)
    {
        var plainBytes = id.ToByteArray();
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

    /// <summary>
    /// Decrypts a URL-safe encrypted identifier back to its raw <see cref="Guid"/> value.
    /// </summary>
    /// <param name="encryptedId">The encrypted identifier received from an API client.</param>
    /// <returns>The decrypted raw database identifier.</returns>
    /// <exception cref="CryptographicException">Thrown when the encrypted payload is malformed or tampered with.</exception>
    /// <exception cref="FormatException">Thrown when the encrypted payload is not valid URL-safe base64.</exception>
    public Guid Decrypt(string encryptedId)
    {
        var encrypted = FromUrlSafeBase64(encryptedId);
        var decrypted = DecryptBytes(encrypted);
        return new Guid(decrypted);
    }

    /// <summary>
    /// Attempts to decrypt an encrypted <see cref="Guid"/> without throwing on invalid input.
    /// </summary>
    /// <param name="encryptedId">The encrypted identifier received from an API client.</param>
    /// <returns>The decrypted <see cref="Guid"/> when valid; otherwise null.</returns>
    public Guid? TryDecrypt(string encryptedId)
    {
        if (string.IsNullOrWhiteSpace(encryptedId)) return null;
        if (Guid.TryParse(encryptedId, out var directGuid)) return directGuid;
        try
        {
            return Decrypt(encryptedId);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Encrypts a required integer identifier into a URL-safe authenticated ciphertext.
    /// </summary>
    /// <param name="id">The raw integer identifier.</param>
    /// <returns>A URL-safe encrypted identifier for API transit.</returns>
    public string EncryptInt(int id)
    {
        var plainBytes = BitConverter.GetBytes(id);
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

    /// <summary>
    /// Decrypts a URL-safe encrypted integer identifier.
    /// </summary>
    /// <param name="encryptedId">The encrypted identifier received from an API client.</param>
    /// <returns>The decrypted integer identifier.</returns>
    /// <exception cref="CryptographicException">Thrown when the encrypted payload is malformed or tampered with.</exception>
    /// <exception cref="FormatException">Thrown when the encrypted payload is not valid URL-safe base64.</exception>
    public int DecryptInt(string encryptedId)
    {
        var encrypted = FromUrlSafeBase64(encryptedId);
        var decrypted = DecryptBytes(encrypted);
        return BitConverter.ToInt32(decrypted, 0);
    }

    /// <summary>
    /// Encrypts a non-empty string into a URL-safe authenticated ciphertext.
    /// Empty and null-compatible values are returned unchanged for legacy configuration compatibility.
    /// </summary>
    /// <param name="plainText">The plaintext string to encrypt.</param>
    /// <returns>The encrypted string, or the original value when it is empty.</returns>
    public string EncryptString(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

    /// <summary>
    /// Decrypts a URL-safe encrypted string.
    /// When legacy plaintext fallback is enabled, non-encrypted values are returned unchanged.
    /// </summary>
    /// <param name="encryptedText">The encrypted string value.</param>
    /// <returns>The decrypted plaintext string.</returns>
    /// <exception cref="CryptographicException">
    /// Thrown when fallback is disabled and the encrypted payload is malformed or tampered with.
    /// </exception>
    /// <exception cref="FormatException">
    /// Thrown when fallback is disabled and the encrypted payload is not valid URL-safe base64.
    /// </exception>
    public string DecryptString(string encryptedText)
    {
        if (string.IsNullOrEmpty(encryptedText))
            return encryptedText;
        try
        {
            var encrypted = FromUrlSafeBase64(encryptedText);
            var decrypted = DecryptBytes(encrypted);
            return Encoding.UTF8.GetString(decrypted);
        }
        catch
        {
            // Fallback for legacy unencrypted secrets
            if (_options.AllowLegacyPlaintextStringFallback)
                return encryptedText;

            throw;
        }
    }

    /// <summary>
    /// AES-GCM encrypt. Output: [Nonce 12B][Tag 16B][Ciphertext].
    /// Nonce is derived deterministically from the symmetric key and plaintext bytes via HMAC-SHA256 (synthetic IV),
    /// guaranteeing identical plaintext IDs produce identical ciphertexts across API calls
    /// while preserving full AES-GCM authenticated encryption, confidentiality, and tamper detection.
    /// </summary>
    private byte[] EncryptBytes(byte[] plainBytes)
    {
        var nonce = new byte[NonceSize];
        using (var hmac = new HMACSHA256(_key))
        {
            var hash = hmac.ComputeHash(plainBytes);
            Buffer.BlockCopy(hash, 0, nonce, 0, NonceSize);
        }

        var ciphertext = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aesGcm = new AesGcm(_key, TagSize);
        aesGcm.Encrypt(nonce, plainBytes, ciphertext, tag);

        // Wire format: [nonce][tag][ciphertext]
        var result = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, result, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, result, NonceSize + TagSize, ciphertext.Length);
        return result;
    }

    /// <summary>
    /// AES-GCM decrypt. Any tampering with nonce, tag, or ciphertext
    /// results in CryptographicException — no information leakage.
    /// </summary>
    private byte[] DecryptBytes(byte[] combined)
    {
        if (combined.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid encrypted data: too short.");

        var nonce = new byte[NonceSize];
        var tag = new byte[TagSize];
        Buffer.BlockCopy(combined, 0, nonce, 0, NonceSize);
        Buffer.BlockCopy(combined, NonceSize, tag, 0, TagSize);

        var ciphertextLength = combined.Length - NonceSize - TagSize;
        var ciphertext = new byte[ciphertextLength];
        Buffer.BlockCopy(combined, NonceSize + TagSize, ciphertext, 0, ciphertextLength);

        var plaintext = new byte[ciphertextLength];
        using var aesGcm = new AesGcm(_key, TagSize);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }

    private static string ToUrlSafeBase64(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] FromUrlSafeBase64(string base64)
    {
        var s = base64.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2:
                s += "==";
                break;
            case 3:
                s += "=";
                break;
        }
        return Convert.FromBase64String(s);
    }
}

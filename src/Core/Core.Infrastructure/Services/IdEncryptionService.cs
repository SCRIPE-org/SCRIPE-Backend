using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration options for ID encryption.
/// Key must be at least 32 characters.
/// </summary>
public class IdEncryptionOptions
{
    public const string SectionName = "IdEncryption";
    public string Key { get; set; } = "your-32-character-secret-key-here!";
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

    private readonly byte[] _key;

    public IdEncryptionService(IOptions<IdEncryptionOptions> options)
    {
        // S0.4: Reject weak keys at startup — no silent padding
        var keyString = options.Value.Key;
        if (string.IsNullOrWhiteSpace(keyString) || keyString.Length < 32)
            throw new InvalidOperationException(
                $"IdEncryption:Key must be at least 32 characters. Current length: {keyString?.Length ?? 0}. "
                    + "Set a strong key in appsettings.Secrets.json or NEXORA_IdEncryption__Key environment variable."
            );

        _key = Encoding.UTF8.GetBytes(keyString[..32]);
    }

    public string Encrypt(Guid id)
    {
        var plainBytes = id.ToByteArray();
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

    public Guid Decrypt(string encryptedId)
    {
        var encrypted = FromUrlSafeBase64(encryptedId);
        var decrypted = DecryptBytes(encrypted);
        return new Guid(decrypted);
    }

    public Guid? TryDecrypt(string encryptedId)
    {
        try
        {
            return Decrypt(encryptedId);
        }
        catch
        {
            return null;
        }
    }

    public string EncryptInt(int id)
    {
        var plainBytes = BitConverter.GetBytes(id);
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

    public int DecryptInt(string encryptedId)
    {
        var encrypted = FromUrlSafeBase64(encryptedId);
        var decrypted = DecryptBytes(encrypted);
        return BitConverter.ToInt32(decrypted, 0);
    }

    public string EncryptString(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var encrypted = EncryptBytes(plainBytes);
        return ToUrlSafeBase64(encrypted);
    }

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
            return encryptedText;
        }
    }

    /// <summary>
    /// AES-GCM encrypt. Output: [Nonce 12B][Tag 16B][Ciphertext].
    /// Each encryption generates a random nonce for semantic security.
    /// </summary>
    private byte[] EncryptBytes(byte[] plainBytes)
    {
        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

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

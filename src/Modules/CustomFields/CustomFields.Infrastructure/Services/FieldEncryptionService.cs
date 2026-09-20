using System.Security.Cryptography;
using System.Text;
using CustomFields.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// Implements authenticated AES-256-GCM encryption at rest for sensitive custom fields.
/// Uses HKDF key derivation from the master secret with domain-specific isolation.
/// Wire format: $enc:gcm:v1$[Base64(12-byte Nonce + 16-byte Tag + Ciphertext)]
/// </summary>
public sealed class FieldEncryptionService : IFieldEncryptionService
{
    private const string EncPrefix = "$enc:gcm:v1$";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _derivedKey;
    private readonly ILogger<FieldEncryptionService> _logger;

    public FieldEncryptionService(
        IConfiguration configuration,
        ILogger<FieldEncryptionService> logger)
    {
        _logger = logger;
        var masterKey = configuration["CustomFields:EncryptionKey"]
            ?? configuration["IdEncryption:Key"]
            ?? "your-32-character-secret-key-here!";

        var masterKeyBytes = Encoding.UTF8.GetBytes(masterKey);
        var info = Encoding.UTF8.GetBytes("SCRIPE:CustomFields:DataAtRest:v1");

        _derivedKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            masterKeyBytes,
            32,
            info: info);
    }

    public bool IsEncrypted(string? value)
    {
        return !string.IsNullOrEmpty(value) && value.StartsWith(EncPrefix, StringComparison.Ordinal);
    }

    public string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText) || IsEncrypted(plainText))
        {
            return plainText;
        }

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using (var aesGcm = new AesGcm(_derivedKey, TagSize))
        {
            aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);
        }

        // Payload: [Nonce (12)][Tag (16)][Ciphertext (N)]
        var payload = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, payload, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, payload, NonceSize + TagSize, cipherBytes.Length);

        return EncPrefix + Convert.ToBase64String(payload);
    }

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText) || !IsEncrypted(cipherText))
        {
            return cipherText;
        }

        try
        {
            var base64 = cipherText[EncPrefix.Length..];
            var payload = Convert.FromBase64String(base64);

            if (payload.Length < NonceSize + TagSize)
            {
                _logger.LogWarning("Malformed encrypted custom field payload; length is too short.");
                return cipherText;
            }

            var nonce = new byte[NonceSize];
            var tag = new byte[TagSize];
            var cipherBytesLength = payload.Length - NonceSize - TagSize;
            var cipherBytes = new byte[cipherBytesLength];

            Buffer.BlockCopy(payload, 0, nonce, 0, NonceSize);
            Buffer.BlockCopy(payload, NonceSize, tag, 0, TagSize);
            Buffer.BlockCopy(payload, NonceSize + TagSize, cipherBytes, 0, cipherBytesLength);

            var plainBytes = new byte[cipherBytesLength];

            using (var aesGcm = new AesGcm(_derivedKey, TagSize))
            {
                aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);
            }

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException ex)
        {
            _logger.LogError(ex, "Failed to decrypt sensitive custom field payload.");
            return "[ENCRYPTED_VALUE_UNREADABLE]";
        }
        catch (FormatException ex)
        {
            _logger.LogError(ex, "Invalid base64 payload in encrypted custom field.");
            return cipherText;
        }
    }
}

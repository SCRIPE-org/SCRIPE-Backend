using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration for ID encryption
/// </summary>
public sealed class IdEncryptionOptions
{
    public const string SectionName = "IdEncryption";

    /// <summary>
    /// Encryption key (should be 32 characters for AES-256)
    /// </summary>
    public string Key { get; set; } = "YourDefaultKeyHere1234567890ABCD";
}

/// <summary>
/// AES-based ID encryption service.
/// Encrypts GUIDs to URL-safe Base64 strings.
/// </summary>
public sealed class IdEncryptionService : IIdEncryptionService
{
    private readonly byte[] _key;
    private readonly byte[] _iv;

    public IdEncryptionService(IOptions<IdEncryptionOptions> options)
    {
        var keyString = options.Value.Key;

        // Derive key using SHA256 for consistent length
        using var sha256 = SHA256.Create();
        _key = sha256.ComputeHash(Encoding.UTF8.GetBytes(keyString));
        _iv = _key[..16]; // Use first 16 bytes as IV
    }

    public string Encrypt(Guid id)
    {
        var bytes = id.ToByteArray();
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.IV = _iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var encrypted = encryptor.TransformFinalBlock(bytes, 0, bytes.Length);

        // Convert to URL-safe Base64
        return Convert.ToBase64String(encrypted)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public Guid Decrypt(string encryptedId)
    {
        if (!TryDecrypt(encryptedId, out var id))
        {
            throw new ArgumentException("Invalid encrypted ID", nameof(encryptedId));
        }
        return id;
    }

    public bool TryDecrypt(string encryptedId, out Guid id)
    {
        id = Guid.Empty;

        try
        {
            // Restore standard Base64
            var base64 = encryptedId
                .Replace('-', '+')
                .Replace('_', '/');

            // Add padding if needed
            switch (base64.Length % 4)
            {
                case 2: base64 += "=="; break;
                case 3: base64 += "="; break;
            }

            var encrypted = Convert.FromBase64String(base64);

            using var aes = Aes.Create();
            aes.Key = _key;
            aes.IV = _iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            var decrypted = decryptor.TransformFinalBlock(encrypted, 0, encrypted.Length);

            if (decrypted.Length != 16)
                return false;

            id = new Guid(decrypted);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public IEnumerable<string> EncryptMany(IEnumerable<Guid> ids)
    {
        return ids.Select(Encrypt);
    }

    public IEnumerable<Guid> DecryptMany(IEnumerable<string> encryptedIds)
    {
        return encryptedIds.Select(Decrypt);
    }
}

using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Configuration options for ID encryption
/// </summary>
public class IdEncryptionOptions
{
    public const string SectionName = "IdEncryption";
    public string Key { get; set; } = "your-32-character-secret-key-here!";
}

/// <summary>
/// AES-based ID encryption service.
/// Encrypts Guid and int IDs to URL-safe base64 strings.
/// </summary>
public sealed class IdEncryptionService : IIdEncryptionService
{
    private readonly byte[] _key;

    public IdEncryptionService(IOptions<IdEncryptionOptions> options)
    {
        var keyString = options.Value.Key;
        if (keyString.Length < 32)
            keyString = keyString.PadRight(32, '0');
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
        try { return Decrypt(encryptedId); }
        catch { return null; }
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

    private byte[] EncryptBytes(byte[] plainBytes)
    {
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.GenerateIV();
        using var encryptor = aes.CreateEncryptor();
        var encrypted = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
        var result = new byte[aes.IV.Length + encrypted.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
        Buffer.BlockCopy(encrypted, 0, result, aes.IV.Length, encrypted.Length);
        return result;
    }

    private byte[] DecryptBytes(byte[] encryptedWithIv)
    {
        using var aes = Aes.Create();
        aes.Key = _key;
        var iv = new byte[16];
        Buffer.BlockCopy(encryptedWithIv, 0, iv, 0, 16);
        aes.IV = iv;
        var encrypted = new byte[encryptedWithIv.Length - 16];
        Buffer.BlockCopy(encryptedWithIv, 16, encrypted, 0, encrypted.Length);
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(encrypted, 0, encrypted.Length);
    }

    private static string ToUrlSafeBase64(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] FromUrlSafeBase64(string base64)
    {
        var s = base64.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
        return Convert.FromBase64String(s);
    }
}

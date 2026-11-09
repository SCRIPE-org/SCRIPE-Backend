using System.Buffers.Binary;
using System.Text;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// Represents the FieldEncryptionService type.
/// </summary>
public sealed partial class FieldEncryptionService
{
    private const byte MagicByteV2 = 0x02;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + 4 + 2 + NonceSize + TagSize; // 35 bytes
    private const string LegacyV1Prefix = "$enc:gcm:v1$";

    internal static byte[] BuildAad(Guid tenantId, Guid entityId, Guid fieldDefinitionId)
    {
        var aad = new byte[48];
        Buffer.BlockCopy(tenantId.ToByteArray(), 0, aad, 0, 16);
        Buffer.BlockCopy(entityId.ToByteArray(), 0, aad, 16, 16);
        Buffer.BlockCopy(fieldDefinitionId.ToByteArray(), 0, aad, 32, 16);
        return aad;
    }

    internal static byte[] PackV2Envelope(
        uint platformKeyId,
        ushort tenantKeyVersion,
        byte[] nonce,
        byte[] tag,
        byte[] cipherBytes
    )
    {
        var payload = new byte[HeaderSize + cipherBytes.Length];
        payload[0] = MagicByteV2;

        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(1, 4), platformKeyId);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(5, 2), tenantKeyVersion);

        Buffer.BlockCopy(nonce, 0, payload, 7, NonceSize);
        Buffer.BlockCopy(tag, 0, payload, 7 + NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, payload, HeaderSize, cipherBytes.Length);

        return payload;
    }

    internal static bool TryUnpackV2Envelope(
        byte[] payload,
        out uint platformKeyId,
        out ushort tenantKeyVersion,
        out byte[] nonce,
        out byte[] tag,
        out byte[] cipherBytes
    )
    {
        platformKeyId = 0;
        tenantKeyVersion = 0;
        nonce = [];
        tag = [];
        cipherBytes = [];

        if (payload.Length < HeaderSize || payload[0] != MagicByteV2)
        {
            return false;
        }

        platformKeyId = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(1, 4));
        tenantKeyVersion = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(5, 2));

        nonce = new byte[NonceSize];
        tag = new byte[TagSize];
        var cipherLength = payload.Length - HeaderSize;
        cipherBytes = new byte[cipherLength];

        Buffer.BlockCopy(payload, 7, nonce, 0, NonceSize);
        Buffer.BlockCopy(payload, 7 + NonceSize, tag, 0, TagSize);
        Buffer.BlockCopy(payload, HeaderSize, cipherBytes, 0, cipherLength);

        return true;
    }

    internal static byte[] XorBytes(byte[] a, byte[] b)
    {
        var result = new byte[Math.Min(a.Length, b.Length)];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = (byte)(a[i] ^ b[i]);
        }
        return result;
    }

    public string EncryptTenantSecret(string rawSecret, int platformKeyId = 0)
    {
        if (string.IsNullOrEmpty(rawSecret))
            return rawSecret;
        var pId = platformKeyId > 0 ? platformKeyId : _keyProvider.GetActiveKeyId();
        var key = _keyProvider.GetMasterKey(pId);
        var secretBytes = Encoding.UTF8.GetBytes(rawSecret);
        var nonce = new byte[NonceSize];
        System.Security.Cryptography.RandomNumberGenerator.Fill(nonce);
        var cipher = new byte[secretBytes.Length];
        var tag = new byte[TagSize];
        using (var aesGcm = new System.Security.Cryptography.AesGcm(key, TagSize))
        {
            aesGcm.Encrypt(nonce, secretBytes, cipher, tag);
        }
        var packed = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, packed, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, packed, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, packed, NonceSize + TagSize, cipher.Length);
        return Convert.ToBase64String(packed);
    }

    public string DecryptTenantSecret(string encryptedSecret, int platformKeyId = 0)
    {
        if (string.IsNullOrEmpty(encryptedSecret))
            return encryptedSecret;
        try
        {
            var packed = Convert.FromBase64String(encryptedSecret);
            if (packed.Length < NonceSize + TagSize)
                return encryptedSecret;
            var pId = platformKeyId > 0 ? platformKeyId : _keyProvider.GetActiveKeyId();
            var key = _keyProvider.GetMasterKey(pId);
            var nonce = new byte[NonceSize];
            var tag = new byte[TagSize];
            var cipherLen = packed.Length - NonceSize - TagSize;
            var cipher = new byte[cipherLen];
            Buffer.BlockCopy(packed, 0, nonce, 0, NonceSize);
            Buffer.BlockCopy(packed, NonceSize, tag, 0, TagSize);
            Buffer.BlockCopy(packed, NonceSize + TagSize, cipher, 0, cipherLen);
            var plain = new byte[cipherLen];
            using (var aesGcm = new System.Security.Cryptography.AesGcm(key, TagSize))
            {
                aesGcm.Decrypt(nonce, cipher, tag, plain);
            }
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return encryptedSecret;
        }
    }
}

using System.Security.Cryptography;
using System.Text;

namespace Core.Application.DataExchange;

/// <summary>
/// RFC 4122 Section 4.3 deterministic UUIDv5 generator using SHA-1 over namespace + name bytes.
/// Used for repeatable cross-module idempotency receipts (e.g. PartyKernel batch creation).
/// </summary>
public static class DeterministicGuid
{
    public static readonly Guid DataExchangeNamespace = Guid.Parse(
        "7d59c9c8-4f6a-4c3e-9a4e-1b2c3d4e5f6a"
    );

    public static Guid CreateV5(Guid namespaceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var nsBytes = namespaceId.ToByteArray();
        SwapGuidByteOrder(nsBytes);

        var nameBytes = Encoding.UTF8.GetBytes(name);
        var combined = new byte[nsBytes.Length + nameBytes.Length];
        nsBytes.CopyTo(combined, 0);
        nameBytes.CopyTo(combined, nsBytes.Length);

        var hash = SHA1.HashData(combined);
        var newGuid = new byte[16];
        Array.Copy(hash, 0, newGuid, 0, 16);

        newGuid[6] = (byte)((newGuid[6] & 0x0F) | (5 << 4));
        newGuid[8] = (byte)((newGuid[8] & 0x3F) | 0x80);

        SwapGuidByteOrder(newGuid);
        return new Guid(newGuid);
    }

    private static void SwapGuidByteOrder(byte[] guid)
    {
        (guid[0], guid[3]) = (guid[3], guid[0]);
        (guid[1], guid[2]) = (guid[2], guid[1]);
        (guid[4], guid[5]) = (guid[5], guid[4]);
        (guid[6], guid[7]) = (guid[7], guid[6]);
    }
}

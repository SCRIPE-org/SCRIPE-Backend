using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Abstractions;

/// <summary>
/// Request-local delivery metadata for one authenticated relay response. Holds no bearer
/// credentials and grants no access. A different token must be validated independently.
/// </summary>
public sealed class SessionRelayDelivery
{
    private sealed record Issuance(byte[] Fingerprint, string Family);

    private Issuance? _issuance;

    /// <summary>Records the family validated during issuance of this response.</summary>
    public void Bind(string accessToken, string family)
    {
        _issuance = new Issuance(SHA256.HashData(Encoding.UTF8.GetBytes(accessToken)), family);
    }

    /// <summary>Returns the recorded family only for the exact token issued here.</summary>
    public string? Match(string accessToken)
    {
        var issued = _issuance;
        return
            issued is not null
            && CryptographicOperations.FixedTimeEquals(
                issued.Fingerprint,
                SHA256.HashData(Encoding.UTF8.GetBytes(accessToken))
            )
            ? issued.Family
            : null;
    }
}

using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Cryptographic ref generation helpers for <see cref="RegisterTenantSelfServiceCommandHandler"/>.
/// </summary>
public sealed partial class RegisterTenantSelfServiceCommandHandler
{
    /// <summary>
    /// Generates a signed, opaque signup reference for the frontend to poll.
    /// </summary>
    private static string GenerateSignupRef(string email, string hmacKey)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var payload = Convert
            .ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var keyBytes = Encoding.UTF8.GetBytes(hmacKey);
        var msgBytes = Encoding.UTF8.GetBytes($"{payload}:{email}");
        var sig = Convert
            .ToBase64String(HMACSHA256.HashData(keyBytes, msgBytes))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return $"{payload}.{sig}";
    }
}

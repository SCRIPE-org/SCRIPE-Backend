using System.Security.Cryptography;
using System.Text;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cryptographic OTP generation and constant-time verification helpers for <see cref="OtpService"/>.
/// </summary>
public sealed partial class OtpService
{
    private bool MatchesCode(OtpCode otp, string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 10)
            return false;

        if (otp.Code.StartsWith('A'))
        {
            if (otp.Code.Length != 10)
                return false;

            var expectedBytes = Encoding.UTF8.GetBytes(otp.Code);
            var providedBytes = Encoding.UTF8.GetBytes(CreateCodeVerifier(otp, code));
            return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
        }

        if (otp.Code.StartsWith('v'))
            return false;

        // Accept pre-upgrade numeric rows only until their existing expiry.
        if (
            otp.Code.Length is < 4 or > 10
            || otp.Code.Any(character => character is < '0' or > '9')
        )
        {
            return false;
        }

        var storedDigest = SHA256.HashData(Encoding.UTF8.GetBytes(otp.Code));
        var inputDigest = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        return otp.Code.Length == code.Length
            && CryptographicOperations.FixedTimeEquals(storedDigest, inputDigest);
    }

    private string CreateCodeVerifier(OtpCode otp, string code)
    {
        var digest = HMACSHA256.HashData(
            _codeVerifierKey,
            Encoding.UTF8.GetBytes(CreateVerifierPayload(otp, code))
        );
        var encoded = Convert
            .ToBase64String(digest.AsSpan(0, 7))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        // Retain 54 bits (9 chars) plus algorithm marker 'A' to fit nvarchar(10).
        return $"A{encoded[..9]}";
    }

    private static string CreateVerifierPayload(OtpCode otp, string code) =>
        $"{otp.Id:N}|{otp.Purpose}|{otp.Email.Length}:{otp.Email}|{code}";

    private static string GenerateCode(int length)
    {
        var code = new char[length];
        for (int i = 0; i < length; i++)
            code[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));

        return new string(code);
    }
}

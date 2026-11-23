using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;
using OtpNet;
using QRCoder;

namespace Identity.Infrastructure.Services;

/// <summary>
/// TOTP-based Two-Factor Authentication service.
/// Compatible with Google Authenticator, Microsoft Authenticator, etc.
/// Works 100% offline - no external API calls.
/// </summary>
public sealed class TfaService : ITfaService
{
    private const int SecretLength = 20; // 160 bits for TOTP

    /// <inheritdoc />
    public TfaSetupResult GenerateSetupInfo(string email, string issuer = "SCRIPE")
    {
        // Generate random secret
        var secretBytes = KeyGeneration.GenerateRandomKey(SecretLength);
        var secret = Base32Encoding.ToString(secretBytes);

        // Create provisioning URI for authenticator apps
        var provisioningUri =
            $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(email)}"
            + $"?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&digits=6&period=30";

        // Generate QR code as Data URI (base64 PNG)
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(
            provisioningUri,
            QRCodeGenerator.ECCLevel.Q
        );
        using var qrCode = new PngByteQRCode(qrCodeData);
        var qrCodeBytes = qrCode.GetGraphic(5);
        var qrCodeDataUri = $"data:image/png;base64,{Convert.ToBase64String(qrCodeBytes)}";

        return new TfaSetupResult(
            Secret: secret,
            QrCodeDataUri: qrCodeDataUri,
            ManualEntryKey: secret
        );
    }

    /// <inheritdoc />
    public bool VerifyCode(string secret, string code) =>
        VerifyCodeWithStep(secret, code, out _);

    /// <inheritdoc />
    public bool VerifyCodeWithStep(string secret, string code, out long matchedStep)
    {
        matchedStep = 0;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return false;

        try
        {
            var secretBytes = Base32Encoding.ToBytes(secret);
            var totp = new Totp(secretBytes);
            // Allow 1 step either side (±30 seconds tolerance; max 90s total active window)
            return totp.VerifyTotp(code.Trim(), out matchedStep, new VerificationWindow(1, 1));
        }
        catch
        {
            matchedStep = 0;
            return false;
        }
    }

    /// <inheritdoc />
    public List<string> GenerateBackupCodes(int count = 10)
    {
        var codes = new List<string>();
        for (int i = 0; i < count; i++)
        {
            // Generate 8-character alphanumeric codes
            codes.Add(GenerateSecureCode(8));
        }
        return codes;
    }

    /// <inheritdoc />
    public string HashBackupCode(string code)
    {
        return HashCode(code);
    }

    /// <inheritdoc />
    public bool VerifyBackupCode(string code, IEnumerable<string> hashedCodes)
    {
        var hashedInput = HashCode(code);
        return hashedCodes.Contains(hashedInput);
    }

    /// <inheritdoc />
    public string HashCode(string code)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string GenerateSecureCode(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // Exclude ambiguous chars
        var bytes = RandomNumberGenerator.GetBytes(length);
        var result = new char[length];
        for (int i = 0; i < length; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }
}

using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Options;
using OtpNet;

namespace Identity.Infrastructure.Services;

/// <summary>
/// TOTP-based Two-Factor Authentication service.
/// Supports encrypted <c>$tfa1$</c> TOTP secret persistence, keyed 80-bit <c>$h1$</c> HMAC backup
/// recovery codes with constant-time comparison, and seamless backward compatibility for legacy records.
/// </summary>
public sealed class TfaService : ITfaService
{
    private const int SecretLength = 20; // 160 bits for TOTP
    private const int BackupCodeLength = 16; // 16 x 5 bits = 80 bits CSPRNG entropy
    private const string EncryptedSecretPrefix = "$tfa1$";
    private const string HmacBackupCodePrefix = "$h1$";
    private const string BackupAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 32 chars (unbiased byte mask)

    private readonly IIdEncryptionService? _idEncryptionService;
    private readonly IQrCodeGenerator _qrCodeGenerator;
    private readonly byte[] _backupCodeHmacKey;

    /// <summary>
    /// Initializes a new instance of the <see cref="TfaService"/> class.
    /// Optional parameters preserve backward compatibility for isolated unit tests.
    /// </summary>
    public TfaService(
        IIdEncryptionService? idEncryptionService = null,
        IOptions<VerificationSettings>? verificationSettings = null,
        IQrCodeGenerator? qrCodeGenerator = null
    )
    {
        _idEncryptionService = idEncryptionService;
        _qrCodeGenerator = qrCodeGenerator ?? new QrCodeGenerator();
        var verifierKey = verificationSettings?.Value?.VerifierKey;
        var keyMaterial = !string.IsNullOrWhiteSpace(verifierKey)
            ? $"scripe:backup-code-hmac:v1:{verifierKey}"
            : "scripe:backup-code-hmac:v1:isolated-fallback";
        _backupCodeHmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
    }

    /// <inheritdoc />
    public TfaSetupResult GenerateSetupInfo(string email, string issuer = "SCRIPE")
    {
        var secretBytes = KeyGeneration.GenerateRandomKey(SecretLength);
        var secret = Base32Encoding.ToString(secretBytes);
        var provisioningUri =
            $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(email)}"
            + $"?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&digits=6&period=30";

        var qrCodeDataUri = _qrCodeGenerator.GeneratePngDataUri(
            provisioningUri,
            pixelsPerModule: 5
        );

        return new TfaSetupResult(
            Secret: secret,
            QrCodeDataUri: qrCodeDataUri,
            ManualEntryKey: secret
        );
    }

    /// <inheritdoc />
    public bool VerifyCode(string secret, string code) => VerifyCodeWithStep(secret, code, out _);

    /// <inheritdoc />
    public bool VerifyCodeWithStep(string secret, string code, out long matchedStep)
    {
        matchedStep = 0;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return false;

        try
        {
            var rawSecret = UnprotectSecret(secret);
            if (string.IsNullOrWhiteSpace(rawSecret))
                return false;

            var secretBytes = Base32Encoding.ToBytes(rawSecret);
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
    public string ProtectSecret(string secret)
    {
        if (
            string.IsNullOrWhiteSpace(secret)
            || secret.StartsWith(EncryptedSecretPrefix, StringComparison.Ordinal)
            || _idEncryptionService is null
        )
        {
            return secret;
        }

        return EncryptedSecretPrefix + _idEncryptionService.EncryptString(secret);
    }

    /// <inheritdoc />
    public string UnprotectSecret(string protectedOrPlainSecret)
    {
        if (string.IsNullOrWhiteSpace(protectedOrPlainSecret))
            return protectedOrPlainSecret;

        if (!protectedOrPlainSecret.StartsWith(EncryptedSecretPrefix, StringComparison.Ordinal))
            return protectedOrPlainSecret;

        if (_idEncryptionService is null)
            return string.Empty;

        try
        {
            var cipherPayload = protectedOrPlainSecret[EncryptedSecretPrefix.Length..];
            return _idEncryptionService.DecryptString(cipherPayload);
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <inheritdoc />
    public List<string> GenerateBackupCodes(int count = 10)
    {
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var raw = GenerateSecureCode(BackupCodeLength);
            codes.Add($"{raw[..4]}-{raw[4..8]}-{raw[8..12]}-{raw[12..16]}");
        }

        return codes;
    }

    /// <inheritdoc />
    public string HashBackupCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        var normalized = NormalizeBackupCode(code);
        var mac = HMACSHA256.HashData(_backupCodeHmacKey, Encoding.UTF8.GetBytes(normalized));
        return HmacBackupCodePrefix + Convert.ToHexString(mac).ToLowerInvariant();
    }

    /// <inheritdoc />
    public bool VerifyBackupCode(string code, IEnumerable<string> hashedCodes)
    {
        if (string.IsNullOrWhiteSpace(code) || hashedCodes is null)
            return false;

        var candidates = hashedCodes as ICollection<string> ?? hashedCodes.ToList();
        if (candidates.Count == 0)
            return false;

        var hmacHash = HashBackupCode(code);
        var rawSha = HashCode(code);
        var trimmedSha = HashCode(code.Trim());
        var normalizedSha = HashCode(NormalizeBackupCode(code));

        var matched = false;
        foreach (var stored in candidates)
        {
            if (string.IsNullOrEmpty(stored))
                continue;

            if (stored.StartsWith(HmacBackupCodePrefix, StringComparison.Ordinal))
            {
                if (FixedTimeEqualsUtf8(stored, hmacHash))
                    matched = true;
            }
            else if (IsLegacySha256Hex(stored))
            {
                if (
                    FixedTimeEqualsUtf8(stored, rawSha)
                    || FixedTimeEqualsUtf8(stored, trimmedSha)
                    || FixedTimeEqualsUtf8(stored, normalizedSha)
                )
                {
                    matched = true;
                }
            }
        }

        return matched;
    }

    /// <inheritdoc />
    public string HashCode(string code)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeBackupCode(string code) =>
        code.Trim()
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();

    private static bool IsLegacySha256Hex(string stored) =>
        stored.Length == 64 && !stored.StartsWith('$');

    private static bool FixedTimeEqualsUtf8(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length
            && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    private static string GenerateSecureCode(int length)
    {
        var bytes = RandomNumberGenerator.GetBytes(length);
        var result = new char[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = BackupAlphabet[bytes[i] & 31];
        }

        return new string(result);
    }
}

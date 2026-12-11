using System.Globalization;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace Compliance.Application.Common;

/// <summary>
/// Canonical blob-key derivation, AES-GCM envelope protection, and retention TTL resolution
/// for encrypted Data Subject Request (DSR) export archives stored in <c>IArtifactStorageService</c>.
/// </summary>
public static class DsrExportArtifactHelper
{
    /// <summary>
    /// Dedicated blob container for encrypted DSR export artifacts.
    /// </summary>
    public const string ContainerName = "compliance-dsr";

    /// <summary>
    /// Versioned envelope prefix ensuring legacy plaintext fallback can never disguise unencrypted blobs.
    /// </summary>
    public const string EncryptedEnvelopePrefix = "SCRIPE-DSR-ENC-V1:";

    /// <summary>
    /// Default retention window (hours) for generated DSR export bundles.
    /// </summary>
    public const int DefaultRetentionHours = 24;

    /// <summary>
    /// Builds the deterministic tenant-isolated blob key for a DSR export bundle without
    /// exposing raw emails or filenames.
    /// </summary>
    public static string BuildBlobKey(Guid? tenantId, Guid dsrId) =>
        $"dsr/{(tenantId.HasValue ? tenantId.Value.ToString("N") : "global")}/{dsrId:N}.json.enc";

    /// <summary>
    /// Encrypts the serialized DSR export JSON into a versioned authenticated ciphertext envelope.
    /// </summary>
    public static string EncryptEnvelope(string plainJson, IIdEncryptionService idEncryption)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainJson);
        ArgumentNullException.ThrowIfNull(idEncryption);

        var encrypted = idEncryption.EncryptString(plainJson);
        if (string.IsNullOrWhiteSpace(encrypted))
        {
            throw new InvalidOperationException(
                "DSR export encryption failed: encryption service produced an empty payload."
            );
        }

        return EncryptedEnvelopePrefix + encrypted;
    }

    /// <summary>
    /// Validates and decrypts a stored DSR export envelope back into plaintext JSON.
    /// </summary>
    public static bool TryDecryptEnvelope(
        string? storedPayload,
        IIdEncryptionService idEncryption,
        out string plainJson
    )
    {
        ArgumentNullException.ThrowIfNull(idEncryption);
        plainJson = string.Empty;

        if (
            string.IsNullOrWhiteSpace(storedPayload)
            || !storedPayload.StartsWith(EncryptedEnvelopePrefix, StringComparison.Ordinal)
        )
        {
            return false;
        }

        var ciphertext = storedPayload[EncryptedEnvelopePrefix.Length..];
        if (string.IsNullOrWhiteSpace(ciphertext))
        {
            return false;
        }

        try
        {
            var decrypted = idEncryption.DecryptString(ciphertext);
            if (string.IsNullOrWhiteSpace(decrypted))
            {
                return false;
            }

            plainJson = decrypted;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Encodes an encrypted envelope as UTF-8 bytes for blob storage upload.
    /// </summary>
    public static byte[] EncodeEnvelopeBytes(string envelope) => Encoding.UTF8.GetBytes(envelope);

    /// <summary>
    /// Resolves the configured DSR export retention TTL in hours, checking
    /// <c>Compliance:DsrExportRetentionHours</c> and <c>Compliance:DsrExportCleanupHours</c>.
    /// </summary>
    public static int ResolveRetentionHours(IConfiguration? configuration)
    {
        if (configuration is null)
        {
            return DefaultRetentionHours;
        }

        if (
            int.TryParse(
                configuration["Compliance:DsrExportRetentionHours"],
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var retentionHours
            )
            && retentionHours > 0
        )
        {
            return retentionHours;
        }

        if (
            int.TryParse(
                configuration["Compliance:DsrExportCleanupHours"],
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var cleanupHours
            )
            && cleanupHours > 0
        )
        {
            return cleanupHours;
        }

        return DefaultRetentionHours;
    }
}

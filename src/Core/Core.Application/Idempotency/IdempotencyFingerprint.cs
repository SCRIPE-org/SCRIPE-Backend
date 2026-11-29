using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Core.Application.Idempotency;

/// <summary>
/// Deterministic SHA-256 request payload fingerprinting and constant-time comparison
/// for durable module-owned idempotency receipts (ADR-039).
/// </summary>
public static class IdempotencyFingerprint
{
    public const string CanonicalVersion = "v1";

    private static readonly JsonSerializerOptions CanonicalJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
    };

    private static readonly string[] ExcludedMetadataProperties =
    [
        "idempotencyKey",
        "IdempotencyKey",
        "requestNonce",
        "RequestNonce",
        "expectedRowVersion",
        "ExpectedRowVersion",
        "rowVersion",
        "RowVersion",
        "keyHash",
        "KeyHash",
        "requestHash",
        "RequestHash",
        "allowNonceFallback",
        "AllowNonceFallback",
        "allowRequestNonceFallback",
        "AllowRequestNonceFallback",
    ];

    /// <summary>
    /// Computes a lowercase hexadecimal SHA-256 digest of a canonical UTF-8 payload string.
    /// </summary>
    public static string ComputeSha256(string canonicalPayload)
    {
        ArgumentNullException.ThrowIfNull(canonicalPayload);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// Computes a deterministic SHA-256 fingerprint from an ordered sequence of domain fields.
    /// </summary>
    public static string ComputeFromFields(params object?[] fields)
    {
        if (fields is null || fields.Length == 0)
            return ComputeSha256(string.Empty);

        var builder = new StringBuilder();
        for (var i = 0; i < fields.Length; i++)
        {
            if (i > 0)
                builder.Append('|');

            builder.Append(FormatField(fields[i]));
        }

        return ComputeSha256(builder.ToString());
    }

    /// <summary>
    /// Computes a deterministic SHA-256 fingerprint by serializing the payload using canonical JSON options,
    /// excluding transport and optimistic-concurrency metadata (<c>IdempotencyKey</c>, <c>ExpectedRowVersion</c>, etc.).
    /// </summary>
    public static string ComputeFromJson<T>(T payload)
    {
        if (payload is null)
        {
            return ComputeSha256("null");
        }

        var node = JsonSerializer.SerializeToNode(payload, CanonicalJsonOptions);
        if (node is JsonObject jsonObject)
        {
            foreach (var prop in ExcludedMetadataProperties)
            {
                jsonObject.Remove(prop);
            }

            return ComputeSha256(jsonObject.ToJsonString(CanonicalJsonOptions));
        }

        var json = JsonSerializer.Serialize(payload, CanonicalJsonOptions);
        return ComputeSha256(json);
    }

    /// <summary>
    /// Compares two SHA-256 digests in constant time using <see cref="CryptographicOperations.FixedTimeEquals"/>.
    /// </summary>
    public static bool HashesMatch(string? storedHash, string? incomingHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash) || string.IsNullOrWhiteSpace(incomingHash))
            return false;

        var left = Encoding.UTF8.GetBytes(storedHash.Trim().ToLowerInvariant());
        var right = Encoding.UTF8.GetBytes(incomingHash.Trim().ToLowerInvariant());

        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static string FormatField(object? value) =>
        value switch
        {
            null => string.Empty,
            string s => s.Trim(),
            DateTime dt => dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            DateTimeOffset dto => dto.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            decimal dec => dec.ToString("0.0000", CultureInfo.InvariantCulture),
            double dbl => dbl.ToString("R", CultureInfo.InvariantCulture),
            float flt => flt.ToString("R", CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
}

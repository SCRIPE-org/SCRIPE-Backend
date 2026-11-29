using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Domain.Primitives;

namespace Identity.Domain.ValueObjects;

/// <summary>
/// Value Object encapsulating the collection of hashed 2FA backup codes.
/// Enforces immutability and behavior for validating/consuming codes.
/// </summary>
public sealed class BackupCodes : ValueObject
{
    private readonly List<string> _hashedCodes;

    private BackupCodes(List<string> hashedCodes)
    {
        _hashedCodes = hashedCodes ?? new List<string>();
    }

    /// <summary>
    /// Creates a <see cref="BackupCodes"/> value object from an existing list of hashed backup codes.
    /// </summary>
    /// <param name="hashedCodes">The collection of hashed backup codes.</param>
    /// <returns>A new <see cref="BackupCodes"/> instance wrapping the provided hashes.</returns>
    public static BackupCodes Create(List<string> hashedCodes)
    {
        return new BackupCodes(hashedCodes);
    }

    /// <summary>
    /// Creates an empty <see cref="BackupCodes"/> value object with no codes.
    /// </summary>
    /// <returns>An empty <see cref="BackupCodes"/> instance.</returns>
    public static BackupCodes CreateEmpty()
    {
        return new BackupCodes(new List<string>());
    }

    /// <summary>
    /// Deserializes a JSON array string into a <see cref="BackupCodes"/> value object,
    /// returning an empty instance if the payload is null, empty, or invalid JSON.
    /// </summary>
    /// <param name="json">The serialized JSON string containing hashed backup codes.</param>
    /// <returns>The deserialized <see cref="BackupCodes"/> instance.</returns>
    public static BackupCodes Deserialize(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return CreateEmpty();
        }
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return new BackupCodes(list ?? new List<string>());
        }
        catch
        {
            return CreateEmpty();
        }
    }

    /// <summary>
    /// Serializes the remaining hashed backup codes into a JSON array string.
    /// </summary>
    /// <returns>A JSON string representing the remaining hashed backup codes.</returns>
    public string Serialize()
    {
        return JsonSerializer.Serialize(_hashedCodes);
    }

    /// <summary>
    /// Determines whether the specified hashed backup code exists in this collection using fixed-time comparison.
    /// </summary>
    /// <param name="hashedCode">The hashed backup code to check.</param>
    /// <returns><c>true</c> if the hashed code is present; otherwise, <c>false</c>.</returns>
    public bool Contains(string hashedCode) => FindFixedTimeMatchIndex(hashedCode) >= 0;

    /// <summary>
    /// Validates and removes the specified hashed backup code using fixed-time comparison so it cannot be reused.
    /// </summary>
    /// <param name="hashedCode">The hashed backup code to consume.</param>
    /// <returns><c>true</c> if the code was found and removed; otherwise, <c>false</c>.</returns>
    public bool Consume(string hashedCode)
    {
        var index = FindFixedTimeMatchIndex(hashedCode);
        if (index >= 0)
        {
            _hashedCodes.RemoveAt(index);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Verifies and consumes a raw backup code against both keyed <c>$h1$</c> HMAC digests and
    /// legacy unsalted SHA-256 64-hex digests using constant-time byte equality.
    /// </summary>
    public bool VerifyAndConsume(string rawCode, Func<string, string> hashBackupCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode) || _hashedCodes.Count == 0)
            return false;

        var primaryHash = hashBackupCode(rawCode);
        var matchedIndex = FindFixedTimeMatchIndex(primaryHash);

        if (matchedIndex < 0 && _hashedCodes.Any(IsLegacySha256Hex))
        {
            var rawSha = ComputeLegacySha256Hex(rawCode);
            var trimmedSha = ComputeLegacySha256Hex(rawCode.Trim());
            var normalized = rawCode
                .Trim()
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToUpperInvariant();
            var normalizedSha = ComputeLegacySha256Hex(normalized);

            for (var i = 0; i < _hashedCodes.Count; i++)
            {
                var candidate = _hashedCodes[i];
                if (!IsLegacySha256Hex(candidate))
                    continue;

                if (
                    FixedTimeEqualsUtf8(candidate, rawSha)
                    || FixedTimeEqualsUtf8(candidate, trimmedSha)
                    || FixedTimeEqualsUtf8(candidate, normalizedSha)
                )
                {
                    if (matchedIndex < 0)
                        matchedIndex = i;
                }
            }
        }

        if (matchedIndex >= 0)
        {
            _hashedCodes.RemoveAt(matchedIndex);
            return true;
        }

        return false;
    }

    private int FindFixedTimeMatchIndex(string? candidate)
    {
        if (string.IsNullOrEmpty(candidate))
            return -1;

        var matchedIndex = -1;
        for (var i = 0; i < _hashedCodes.Count; i++)
        {
            if (FixedTimeEqualsUtf8(_hashedCodes[i], candidate) && matchedIndex < 0)
                matchedIndex = i;
        }
        return matchedIndex;
    }

    private static bool IsLegacySha256Hex(string? hash) =>
        !string.IsNullOrEmpty(hash) && !hash.StartsWith('$') && hash.Length == 64;

    private static string ComputeLegacySha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static bool FixedTimeEqualsUtf8(string? a, string? b)
    {
        if (a is null || b is null)
            return false;
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length
            && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    /// <summary>
    /// Gets the read-only list of remaining hashed backup codes.
    /// </summary>
    public IReadOnlyList<string> HashedCodes => _hashedCodes.AsReadOnly();

    /// <summary>
    /// Returns the ordered sequence of hashed backup codes used for structural equality comparisons.
    /// </summary>
    /// <returns>An ordered sequence of equality components.</returns>
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var code in _hashedCodes.OrderBy(x => x))
        {
            yield return code;
        }
    }
}

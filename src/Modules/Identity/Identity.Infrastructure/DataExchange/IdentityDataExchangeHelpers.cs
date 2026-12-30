using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.DataExchange;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Shared helper primitives and OWASP security guards for Identity <see cref="IEntityDataExchangeProvider"/> implementations.
/// </summary>
internal static partial class IdentityDataExchangeHelpers
{
    /// <summary>
    /// Normalized column names that are blocked from data-exchange import and export for OWASP security hygiene.
    /// </summary>
    public static readonly HashSet<string> BlockedSensitiveColumnNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "Password",
        "PasswordHash",
        "SecurityStamp",
        "TwoFactorSecret",
        "TotpSecret",
        "BackupCodesJson",
        "RecoveryCodes",
        "AccountSetupToken",
        "AccountSetupTokenHash",
        "AccountSetupTokenExpiry",
        "MagicLinkTokenHash",
        "MagicLinkTokenExpiry",
        "PasswordResetToken",
        "PasswordResetTokenHash",
        "PasswordResetTokenExpiry",
        "RefreshToken",
        "FailedLoginAttempts",
        "LockoutEnd",
        "PasswordLastChanged",
        "UsernameLastChanged",
        "IsTwoFactorEnabled",
        "LastTwoFactorCodeUsed",
        "LastTwoFactorCodeUsedAt",
        "MustChangePassword",
        "IsSuperUser",
        "IsProtected",
        "IsSystem",
        "IsSystemProtectedUser",
        "IsLastSuperUserInTenant",
        "IsProcessingRestricted",
        "UserSettingsJson",
        "Providers",
        "TenantId",
        "IsDeleted",
        "DeletedAt",
        "DeletedBy",
        "CreatedBy",
        "ModifiedBy",
        "UpdatedBy",
        "RowVersion",
    };

    /// <summary>
    /// Reads and trims a string cell value from a row dictionary, treating null placeholders as <see langword="null"/>.
    /// </summary>
    public static string? GetValue(IReadOnlyDictionary<string, string?> values, string key)
    {
        if (!values.TryGetValue(key, out var val) || string.IsNullOrWhiteSpace(val))
            return null;

        var trimmed = val.Trim();
        return SpreadsheetValueNormalizer.IsNullPlaceholder(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// Returns whether <paramref name="key"/> is present in the execution context's mapped field set.
    /// </summary>
    public static bool HasMappedField(DataExchangeExecutionContext context, string key) =>
        context.MappedFields.Contains(key);

    /// <summary>
    /// Constructs a standardized row validation error for the specified cell key.
    /// </summary>
    public static DataExchangeRowValidationError Error(
        DataExchangeRowPayload row,
        string columnKey,
        string code,
        string message
    ) => new(row.RowNumber, row.SheetName, columnKey, code, message);

    /// <summary>
    /// Normalizes selected export column names, ensuring <c>Id</c> is included whenever custom fields are selected.
    /// </summary>
    public static HashSet<string>? NormalizeSelectedColumns(IReadOnlyList<string>? selected)
    {
        if (selected is not { Count: > 0 })
            return null;

        var set = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
        if (set.Any(c => c.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)))
            set.Add("Id");
        return set;
    }

    /// <summary>
    /// Writes a column value into the export row dictionary if selected, redacting restricted fields to <see langword="null"/>.
    /// </summary>
    public static void TryAddColumn(
        IDictionary<string, string?> target,
        IReadOnlySet<string>? selectedColumns,
        IReadOnlySet<string> restrictedFields,
        string key,
        string? value
    )
    {
        if (selectedColumns is { Count: > 0 } && !selectedColumns.Contains(key))
            return;

        target[key] = restrictedFields.Contains(key) ? null : value;
    }

    /// <summary>
    /// Generates a URL-safe 256-bit cryptographically random token.
    /// </summary>
    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    /// <summary>
    /// Computes the Base64-encoded SHA-256 hash of a token.
    /// </summary>
    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// Generates a high-entropy random placeholder password for accounts whose real credential is set out-of-band.
    /// </summary>
    public static string GenerateDummyUnusablePassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    /// <summary>
    /// Generates a strong 16-character one-time credential meeting upper/lower/digit/symbol policy.
    /// Never logged or persisted — returned once in memory only.
    /// </summary>
    public static string GenerateOneTimePassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%^&*-_";
        var all = upper + lower + digits + symbols;

        Span<char> chars = stackalloc char[16];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];

        for (var i = 4; i < chars.Length; i++)
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];

        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    /// <summary>
    /// Ensures an operational username carries the required <c>{tenantCode}_</c> prefix.
    /// </summary>
    public static string BuildPrefixedOperationalUsername(string tenantCode, string rawUsername)
    {
        var clean = rawUsername.Trim();
        var prefix = $"{tenantCode}_";
        return clean.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? clean
            : $"{prefix}{clean}";
    }

    /// <summary>
    /// Resolves an explicit entity UUID from the mapped <c>Id</c> column or resolved <c>ExternalKey</c> lookup map.
    /// </summary>
    public static Guid? TryResolveTargetId(DataExchangeRowPayload row)
    {
        if (GetValue(row.Values, "Id") is { } rawId && Guid.TryParse(rawId, out var parsedId))
            return parsedId;

        if (
            row.ResolvedLookups is not null
            && row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
        )
            return extId;

        return null;
    }
}

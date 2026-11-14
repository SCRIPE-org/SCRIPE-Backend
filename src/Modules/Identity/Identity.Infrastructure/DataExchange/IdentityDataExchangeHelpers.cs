using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Shared helper primitives and OWASP security guards for Identity <see cref="IEntityDataExchangeProvider"/> implementations.
/// </summary>
internal static class IdentityDataExchangeHelpers
{
    public static readonly HashSet<string> BlockedSensitiveColumnNames = new(StringComparer.OrdinalIgnoreCase)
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
        "IsSuperAdmin",
        "IsProtected",
        "IsSystem",
        "IsSystemProtectedAdmin",
        "IsLastSuperAdminInTenant",
        "IsProcessingRestricted",
        "AdminSettingsJson",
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

    public static string? GetValue(IReadOnlyDictionary<string, string?> values, string key)
    {
        if (!values.TryGetValue(key, out var val) || string.IsNullOrWhiteSpace(val))
            return null;

        var trimmed = val.Trim();
        return SpreadsheetValueNormalizer.IsNullPlaceholder(trimmed) ? null : trimmed;
    }

    public static bool HasMappedField(DataExchangeExecutionContext context, string key) =>
        context.MappedFields.Contains(key);

    public static DataExchangeRowValidationError Error(
        DataExchangeRowPayload row,
        string columnKey,
        string code,
        string message
    ) => new(row.RowNumber, row.SheetName, columnKey, code, message);

    public static HashSet<string>? NormalizeSelectedColumns(IReadOnlyList<string>? selected)
    {
        if (selected is not { Count: > 0 })
            return null;

        var set = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
        if (set.Any(c => c.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)))
            set.Add("Id");
        return set;
    }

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

    public static bool TryParseBool(string? raw, out bool value) =>
        SpreadsheetValueNormalizer.TryParseBooleanStrict(raw, out value);

    public static bool TryParseUtcDateTime(string? raw, string? timeZoneId, out DateTime utcValue) =>
        SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
            raw,
            explicitFormat: null,
            sourceTimeZoneId: timeZoneId,
            out utcValue
        );

    public static bool TryResolveEnum<TEnum>(string? raw, out TEnum value)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            value = default;
            return false;
        }

        var trimmed = raw.Trim();
        if (Enum.TryParse(trimmed, ignoreCase: true, out value) && Enum.IsDefined(value))
            return true;

        var normalizedKey = SpreadsheetValueNormalizer.NormalizeTokenKey(trimmed);
        if (string.IsNullOrEmpty(normalizedKey))
        {
            value = default;
            return false;
        }

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(
                    SpreadsheetValueNormalizer.NormalizeTokenKey(candidate.ToString()),
                    normalizedKey,
                    StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    public static string? NormalizeEmail(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return null;

        var normalized = SpreadsheetValueNormalizer.NormalizeEmailAddress(raw);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToLowerInvariant();
    }

    public static bool IsValidEmail(string? email, int maxLength = 200)
    {
        var normalized = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            return false;

        return MailAddress.TryCreate(normalized, out var addr)
            && string.Equals(addr.Address, normalized, StringComparison.OrdinalIgnoreCase);
    }

    public static string? NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return null;

        var normalized = SpreadsheetValueNormalizer.NormalizePhoneNumber(raw);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    public static bool TryValidatePhoneNumber(
        string? raw,
        int maxLength,
        out string errorCode,
        out string errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            errorCode = string.Empty;
            errorMessage = string.Empty;
            return true;
        }

        var digitsNormalized = SpreadsheetValueNormalizer.NormalizeDigits(raw);
        if (SpreadsheetValueNormalizer.LooksLikeScientificNotation(digitsNormalized))
        {
            errorCode = "SCIENTIFIC_NOTATION_CORRUPTION";
            errorMessage = $"Phone value '{raw}' appears corrupted into scientific notation.";
            return false;
        }

        var digitCount = digitsNormalized.Count(char.IsDigit);
        if (digitCount < 6)
        {
            errorCode = "INVALID_PHONE";
            errorMessage = $"Phone value '{raw}' must contain at least 6 digits.";
            return false;
        }

        var normalized = NormalizePhone(raw);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
        {
            errorCode = "MAX_LENGTH_EXCEEDED";
            errorMessage = $"Phone value '{raw}' exceeds maximum length of {maxLength}.";
            return false;
        }

        errorCode = string.Empty;
        errorMessage = string.Empty;
        return true;
    }

    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }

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

        // Fisher-Yates shuffle with CSPRNG
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    public static IReadOnlyList<string> ParseRoleCodes(string? raw) =>
        ParseDelimitedCodes(raw);

    public static IReadOnlyList<string> ParseDelimitedCodes(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        return raw
            .Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string FormatUtcTimestamp(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc
            ? value
            : value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public static string? FormatUtcTimestamp(DateTime? value) =>
        value.HasValue ? FormatUtcTimestamp(value.Value) : null;

    public static bool TryParseGender(string? raw, out int? value)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            value = null;
            return true;
        }

        if (TryResolveEnum<Gender>(raw, out var parsed))
        {
            value = (int)parsed;
            return true;
        }

        value = null;
        return false;
    }

    public static string? FormatGender(int? value) =>
        value.HasValue && Enum.IsDefined(typeof(Gender), value.Value)
            ? ((Gender)value.Value).ToString()
            : null;

    public static string BuildPrefixedAdminUsername(string tenantCode, string rawUsername)
    {
        var clean = rawUsername.Trim();
        var prefix = $"{tenantCode}_";
        return clean.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? clean
            : $"{prefix}{clean}";
    }

    internal sealed class ActorCurrentUserProxy(ICurrentUser inner, Guid actorUserId, Guid tenantId) : ICurrentUser
    {
        public Guid? Id => actorUserId;
        public string? Username => inner.Username;
        public bool IsAuthenticated => true;
        public bool IsAdmin => inner.IsAdmin;
        public bool IsSuperAdmin => inner.IsSuperAdmin;
        public bool IsSystemProtectedAdmin => inner.IsSystemProtectedAdmin;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => inner.ClaimTenantId ?? tenantId;
        public string? TenantHierarchyPath => inner.TenantHierarchyPath;
        public bool IncludeChildTenants => inner.IncludeChildTenants;
        public Guid? ContextTenantId => tenantId;
        public IEnumerable<string> Roles => inner.Roles;
        public IEnumerable<string> Permissions => inner.Permissions;
        public bool HasPermission(string permission) => inner.HasPermission(permission);
        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) => inner.HasPermissionForTenant(permission, targetTenantId);
        public bool CanAccessTenant(Guid? targetTenantId) => inner.CanAccessTenant(targetTenantId);
        public bool HasRole(string role) => inner.HasRole(role);
        public string? GetClaim(string claimType) => inner.GetClaim(claimType);
        public IReadOnlyDictionary<string, List<string>> RestrictedFields => inner.RestrictedFields;
        public IReadOnlyDictionary<string, string> PermissionScopes => inner.PermissionScopes;
        public string? IpAddress => inner.IpAddress;
        public string? UserAgent => inner.UserAgent;
    }
}

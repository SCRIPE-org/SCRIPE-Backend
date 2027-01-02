using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.DataExchange;

namespace Core.Application.Abstractions.CanonicalContracts;

/// <summary>
/// Semantic data type assigned to a field in a canonical cross-module contract.
/// </summary>
public enum CanonicalFieldKind
{
    /// <summary>Exact JSON string value.</summary>
    Text = 1,

    /// <summary>Exact 64-bit integer without fractional or exponential notation.</summary>
    WholeNumber = 2,

    /// <summary>Exact decimal number without rounding or lossy scientific notation.</summary>
    DecimalNumber = 3,

    /// <summary>Native JSON boolean (<c>true</c> or <c>false</c>).</summary>
    Boolean = 4,

    /// <summary>ISO 8601 / RFC 3339 timestamp with explicit UTC (<c>Z</c>) or numeric offset.</summary>
    UtcTimestamp = 5,

    /// <summary>Calendar date in strict <c>yyyy-MM-dd</c> format with no time component.</summary>
    CalendarDate = 6,

    /// <summary>Canonical hyphenated GUID (<c>D</c> format).</summary>
    Uuid = 7,

    /// <summary>Active ISO 4217 alpha-3 legal-tender currency code.</summary>
    CurrencyCode = 8,

    /// <summary>Assigned ISO 3166-1 alpha-2 country or territory code.</summary>
    CountryCode = 9,

    /// <summary>Registered, non-deprecated BCP 47 two-letter primary language subtag.</summary>
    LanguageCode = 10,

    /// <summary>Conservative email value validated via <c>ContactSearchNormalizer</c>.</summary>
    Email = 11,

    /// <summary>Region-scoped phone value validated via <c>ContactSearchNormalizer</c>.</summary>
    Phone = 12,

    /// <summary>Closed-set string token matching declared <see cref="CanonicalFieldSemanticDescriptor.AllowedValues"/>.</summary>
    EnumValue = 13,

    /// <summary>Scoped external identifier string from an upstream system.</summary>
    ExternalIdentifier = 14,

    /// <summary>Nested JSON object value.</summary>
    StructuredObject = 15,

    /// <summary>JSON array value.</summary>
    StructuredArray = 16,
}

/// <summary>
/// Data sensitivity classification governing diagnostic redaction and quarantine safety.
/// </summary>
public enum CanonicalSensitivityLevel
{
    /// <summary>Safe for non-sensitive diagnostic output.</summary>
    Public = 0,

    /// <summary>Internal operational metadata; still bounded and control-char sanitized.</summary>
    Internal = 1,

    /// <summary>Confidential business data; redacted from diagnostic summaries.</summary>
    Confidential = 2,

    /// <summary>Personal data (PII); always redacted from diagnostic summaries.</summary>
    PersonalData = 3,

    /// <summary>Credential or secret material; rejected from canonical mapping and always redacted.</summary>
    SecretCredential = 4,
}

/// <summary>
/// Version compatibility policy enforced between an inbound source schema version and a contract version.
/// </summary>
public enum CanonicalVersionCompatibilityMode
{
    /// <summary>Major, minor, and patch versions must match exactly.</summary>
    Exact = 1,

    /// <summary>Major must match and source minor must not exceed the contract minor version.</summary>
    SameMajorUpToConsumerMinor = 2,

    /// <summary>Any minor/patch version within the same major version is accepted.</summary>
    SameMajorAnyMinor = 3,
}

/// <summary>
/// Semantic version triple (<c>Major.Minor.Patch</c>) identifying canonical and source contract versions.
/// </summary>
public readonly record struct CanonicalContractVersion(int Major, int Minor, int Patch)
    : IComparable<CanonicalContractVersion>
{
    /// <summary>True when all three numeric components are non-negative.</summary>
    public bool IsValid => Major >= 0 && Minor >= 0 && Patch >= 0;

    /// <summary>
    /// Strictly parses a <c>Major.Minor.Patch</c> version string without leading zeros, whitespace,
    /// sign prefixes, or pre-release suffixes.
    /// </summary>
    public static bool TryParse(string? raw, out CanonicalContractVersion version)
    {
        version = default;
        if (string.IsNullOrEmpty(raw))
            return false;

        var parts = raw.Split('.');
        if (parts.Length != 3)
            return false;

        if (
            !TryParseNonNegativeSegment(parts[0], out var major)
            || !TryParseNonNegativeSegment(parts[1], out var minor)
            || !TryParseNonNegativeSegment(parts[2], out var patch)
        )
        {
            return false;
        }

        version = new CanonicalContractVersion(major, minor, patch);
        return true;
    }

    /// <summary>
    /// Evaluates whether this source version satisfies <paramref name="expected"/> under <paramref name="mode"/>.
    /// </summary>
    public bool IsCompatibleWith(
        CanonicalContractVersion expected,
        CanonicalVersionCompatibilityMode mode = CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor
    )
    {
        if (!IsValid || !expected.IsValid)
            return false;

        return mode switch
        {
            CanonicalVersionCompatibilityMode.Exact => Major == expected.Major
                && Minor == expected.Minor
                && Patch == expected.Patch,
            CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor => Major == expected.Major
                && Minor <= expected.Minor,
            CanonicalVersionCompatibilityMode.SameMajorAnyMinor => Major == expected.Major,
            _ => false,
        };
    }

    /// <inheritdoc />
    public int CompareTo(CanonicalContractVersion other)
    {
        var majorCmp = Major.CompareTo(other.Major);
        if (majorCmp != 0)
            return majorCmp;

        var minorCmp = Minor.CompareTo(other.Minor);
        return minorCmp != 0 ? minorCmp : Patch.CompareTo(other.Patch);
    }

    /// <inheritdoc />
    public override string ToString() => $"{Major}.{Minor}.{Patch}";

    public static bool operator <(CanonicalContractVersion left, CanonicalContractVersion right) =>
        left.CompareTo(right) < 0;

    public static bool operator <=(CanonicalContractVersion left, CanonicalContractVersion right) =>
        left.CompareTo(right) <= 0;

    public static bool operator >(CanonicalContractVersion left, CanonicalContractVersion right) =>
        left.CompareTo(right) > 0;

    public static bool operator >=(CanonicalContractVersion left, CanonicalContractVersion right) =>
        left.CompareTo(right) >= 0;

    private static bool TryParseNonNegativeSegment(string segment, out int value)
    {
        value = 0;
        if (segment.Length == 0)
            return false;

        if (segment.Length > 1 && segment[0] == '0')
            return false;

        foreach (var ch in segment)
        {
            if (ch is < '0' or > '9')
                return false;
        }

        return int.TryParse(
            segment,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out value
        );
    }
}

/// <summary>
/// Explicit origin and schema version metadata attached to an inbound canonical payload.
/// </summary>
/// <param name="SourceSystem">Stable upstream system identifier (e.g., <c>stripe</c>, <c>legacy-erp</c>).</param>
/// <param name="SchemaName">Upstream logical schema or object name (e.g., <c>invoice</c>, <c>party</c>).</param>
/// <param name="ContractVersion">Declared canonical contract version implemented by this payload.</param>
/// <param name="SourceRecordVersion">Optional upstream revision, sequence, or ETag token.</param>
public sealed record CanonicalSourceVersion(
    string SourceSystem,
    string SchemaName,
    CanonicalContractVersion ContractVersion,
    string? SourceRecordVersion = null
);

/// <summary>
/// Scoped external identifier linking an upstream source key without claiming internal identity ownership.
/// </summary>
/// <param name="SourceSystem">Upstream system owning the identifier namespace.</param>
/// <param name="Namespace">Identifier namespace within the source system (e.g., <c>customer_id</c>, <c>tax_id</c>).</param>
/// <param name="Value">Raw external identifier token as emitted by the source system.</param>
/// <param name="IsPrimary">Whether the source designates this identifier as primary in its namespace.</param>
/// <param name="ScopeVersion">Optional version token describing identifier formatting/scoping rules.</param>
/// <param name="AccountId">Owner-resolved provider account. Null denotes a provider-wide namespace and never matches an account.</param>
public sealed record CanonicalExternalIdentifier(
    string SourceSystem,
    string Namespace,
    string Value,
    bool IsPrimary = false,
    string? ScopeVersion = null,
    Guid? AccountId = null
)
{
    /// <summary>
    /// Returns the normalized namespace scope key (<c>source:namespace</c>) for display only. Matching uses separate, account-scoped components.
    /// </summary>
    public string ToNamespaceKey() =>
        string.Concat(
            (SourceSystem ?? string.Empty).Trim().ToLowerInvariant(),
            ":",
            (Namespace ?? string.Empty).Trim().ToLowerInvariant()
        );

    /// <summary>
    /// Returns a privacy-safe SHA-256 fingerprint suitable for logs and quarantine triage without exposing raw values.
    /// </summary>
    public string ToRedactedFingerprint()
    {
        var canonicalPayload = JsonSerializer.SerializeToUtf8Bytes(
            new[]
            {
                (SourceSystem ?? string.Empty).Trim().ToLowerInvariant(),
                (Namespace ?? string.Empty).Trim().ToLowerInvariant(),
                AccountId?.ToString("D"),
                Value,
                ScopeVersion ?? string.Empty,
            }
        );
        var hash = SHA256.HashData(canonicalPayload);
        return "sha256:" + Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }
}

/// <summary>
/// Declarative semantic definition of one field inside a <see cref="CanonicalEntityContract"/>.
/// </summary>
/// <param name="FieldKey">Canonical field key (must be unique within a contract).</param>
/// <param name="Kind">Semantic data type governing strict parsing and validation.</param>
/// <param name="IsRequired">Whether the field must be present in every payload.</param>
/// <param name="IsNullable">Whether an explicit JSON <c>null</c> value is permitted.</param>
/// <param name="Sensitivity">Sensitivity classification driving diagnostic redaction.</param>
/// <param name="MaxLength">Optional maximum UTF-16 length for string-like values.</param>
/// <param name="MinDecimal">Optional inclusive lower bound for integer or decimal values.</param>
/// <param name="MaxDecimal">Optional inclusive upper bound for integer or decimal values.</param>
/// <param name="MaxDecimalScale">Optional maximum fractional digits permitted for decimals (never rounded).</param>
/// <param name="AllowedValues">Closed-set allowed tokens when <paramref name="Kind"/> is <see cref="CanonicalFieldKind.EnumValue"/>.</param>
/// <param name="DefaultRegionCode">Explicit ISO 3166-1 alpha-2 region code for <see cref="CanonicalFieldKind.Phone"/>.</param>
/// <param name="RejectLossyCoercion">When <c>true</c> (default), rejects numeric/string/date/enum coercions that lose precision or fidelity.</param>
/// <param name="Description">Optional concise semantic documentation for contract catalogs.</param>
public sealed record CanonicalFieldSemanticDescriptor(
    string FieldKey,
    CanonicalFieldKind Kind,
    bool IsRequired = false,
    bool IsNullable = true,
    CanonicalSensitivityLevel Sensitivity = CanonicalSensitivityLevel.Internal,
    int? MaxLength = null,
    decimal? MinDecimal = null,
    decimal? MaxDecimal = null,
    int? MaxDecimalScale = null,
    IReadOnlyList<string>? AllowedValues = null,
    string? DefaultRegionCode = null,
    bool RejectLossyCoercion = true,
    string? Description = null
)
{
    /// <summary>
    /// Optional exact unit for a numeric field. When declared, each non-null input must
    /// be an object with just "value" and "unit". Unitless fields retain scalar input.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Unit { get; init; }
}

/// <summary>
/// Immutable versioned contract defining the accepted field semantics, source allowlist,
/// and compatibility policy for a canonical cross-module payload.
/// </summary>
/// <param name="ContractKey">Stable domain-first contract key (e.g., <c>commerce.invoice-snapshot</c>).</param>
/// <param name="ContractVersion">Authoritative contract version exposed by the consumer.</param>
/// <param name="Fields">Declared semantic field descriptors.</param>
/// <param name="SupportedSourceSystems">Optional case-insensitive allowlist of permitted upstream sources.</param>
/// <param name="AllowUnknownFields">When <c>false</c> (default), rejects undeclared payload fields fail-closed.</param>
/// <param name="VersionCompatibility">Compatibility policy applied to inbound <see cref="CanonicalSourceVersion.ContractVersion"/>.</param>
public sealed record CanonicalEntityContract(
    string ContractKey,
    CanonicalContractVersion ContractVersion,
    IReadOnlyList<CanonicalFieldSemanticDescriptor> Fields,
    IReadOnlySet<string>? SupportedSourceSystems = null,
    bool AllowUnknownFields = false,
    CanonicalVersionCompatibilityMode VersionCompatibility =
        CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor
);

/// <summary>
/// Inbound canonical payload envelope submitted for deterministic validation and quarantine evaluation.
/// Contains logical tenant ID and external identifiers only — zero cross-module EF navigation properties.
/// </summary>
/// <param name="TenantId">Authoritative owning tenant identifier.</param>
/// <param name="TargetContractKey">Contract key the producer claims this payload conforms to.</param>
/// <param name="Source">Origin system and declared schema version metadata.</param>
/// <param name="ExternalIdentifiers">Scoped external identifiers attached to this payload.</param>
/// <param name="Fields">Raw JSON field map preserving exact JSON value kinds and numeric lexemes.</param>
/// <param name="CorrelationId">Optional correlation identifier for distributed tracing and quarantine triage.</param>
/// <param name="CapturedAtUtc">Optional capture timestamp; must carry <see cref="DateTimeKind.Utc"/> when supplied.</param>
public sealed record CanonicalContractEnvelope(
    Guid TenantId,
    string TargetContractKey,
    CanonicalSourceVersion Source,
    IReadOnlyList<CanonicalExternalIdentifier> ExternalIdentifiers,
    IReadOnlyDictionary<string, JsonElement> Fields,
    string? CorrelationId = null,
    DateTime? CapturedAtUtc = null
);

/// <summary>
/// Redaction and sanitization helper ensuring canonical validation issues and quarantine diagnostics
/// never leak credentials, PII, raw external identifier values, or BiDi/control characters.
/// Reuses <see cref="DataExchangeSecurityPolicy"/> and <see cref="CsvFormulaGuard"/> directly.
/// </summary>
public static class CanonicalDiagnosticSanitizer
{
    // Arbitrary inbound strings may themselves be private identifiers, even when short.
    internal static string OpaqueToken(string? raw) =>
        "sha256:" + Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(raw ?? string.Empty)).AsSpan(0, 16)
        );

    public const string RedactedToken = "[REDACTED]";
    public const int MaxDiagnosticKeyLength = 64;
    public const int MaxDiagnosticSummaryLength = 512;

    /// <summary>
    /// Returns <c>true</c> if the field key or descriptor prohibits echoing its value in diagnostics.
    /// </summary>
    public static bool IsForbiddenSecretField(string? fieldKey) =>
        DataExchangeSecurityPolicy.IsHardDeniedField(fieldKey);

    /// <summary>
    /// Returns <c>true</c> if the field's value must be redacted in diagnostics and quarantine records.
    /// </summary>
    public static bool ShouldRedactValue(
        string? fieldKey,
        CanonicalFieldSemanticDescriptor? descriptor = null
    )
    {
        if (IsForbiddenSecretField(fieldKey))
            return true;

        if (descriptor is null)
            return false;

        if (descriptor.Sensitivity >= CanonicalSensitivityLevel.Confidential)
            return true;

        return descriptor.Kind
            is CanonicalFieldKind.Email
                or CanonicalFieldKind.Phone
                or CanonicalFieldKind.ExternalIdentifier;
    }

    /// <summary>
    /// Returns a bounded, BiDi-stripped, ASCII-safe field key token for diagnostics.
    /// Keys that exceed <see cref="MaxDiagnosticKeyLength"/> or contain unexpected characters
    /// are replaced with a deterministic SHA-256 fingerprint so token-as-key payloads cannot leak.
    /// </summary>
    public static string SanitizeFieldKey(string? fieldKey)
    {
        if (string.IsNullOrWhiteSpace(fieldKey))
            return "<empty>";

        var cleaned = CsvFormulaGuard.StripBidiControls(fieldKey.Trim());
        if (
            cleaned.Length == 0
            || cleaned.Length > MaxDiagnosticKeyLength
            || !IsSafeIdentifierToken(cleaned)
        )
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(cleaned));
            return $"<key:sha256:{Convert.ToHexStringLower(hash.AsSpan(0, 6))}>";
        }

        return cleaned;
    }

    /// <summary>
    /// Returns a bounded, BiDi-stripped, control-character-free diagnostic text string.
    /// </summary>
    public static string SanitizeSummaryText(string? summary, int maxLength = MaxDiagnosticSummaryLength)
    {
        if (string.IsNullOrWhiteSpace(summary) || maxLength <= 0)
            return string.Empty;

        var stripped = CsvFormulaGuard.StripBidiControls(summary);
        var sb = new StringBuilder(Math.Min(stripped.Length, maxLength));
        foreach (var ch in stripped)
        {
            if (sb.Length >= maxLength)
                break;

            sb.Append(char.IsControl(ch) ? ' ' : ch);
        }

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Masks a diagnostic value when sensitive, or returns a sanitized bounded placeholder descriptor.
    /// Raw untrusted values are never echoed into quarantine diagnostics.
    /// </summary>
    public static string DescribeValueSafely(
        string? fieldKey,
        CanonicalFieldSemanticDescriptor? descriptor = null,
        string? safeMetadata = null
    )
    {
        if (ShouldRedactValue(fieldKey, descriptor) || string.IsNullOrWhiteSpace(safeMetadata))
            return RedactedToken;

        return SanitizeSummaryText(safeMetadata, maxLength: 64);
    }

    private static bool IsSafeIdentifierToken(string value)
    {
        foreach (var ch in value)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('_' or '-' or '.' or ':' or '[' or ']'))
                return false;
        }

        return true;
    }
}

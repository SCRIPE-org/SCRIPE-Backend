using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Search;
using Core.Domain.ReferenceData;

namespace Core.Application.Abstractions.CanonicalContracts;

/// <summary>
/// Stable machine-readable error codes emitted by <see cref="CanonicalMappingValidator"/>
/// and consumed by <see cref="CanonicalQuarantineProcessor"/>.
/// </summary>
public static class CanonicalContractErrorCodes
{
    public const string TenantRequired = "CANONICAL_TENANT_REQUIRED";
    public const string ContractInvalid = "CANONICAL_CONTRACT_INVALID";
    public const string ContractMismatch = "CANONICAL_CONTRACT_MISMATCH";
    public const string SourceUnsupported = "CANONICAL_SOURCE_UNSUPPORTED";
    public const string SourceVersionInvalid = "CANONICAL_SOURCE_VERSION_INVALID";
    public const string SourceVersionIncompatible = "CANONICAL_SOURCE_VERSION_INCOMPATIBLE";
    public const string FieldMissing = "CANONICAL_FIELD_MISSING";
    public const string FieldNullNotAllowed = "CANONICAL_FIELD_NULL_NOT_ALLOWED";
    public const string FieldUnknown = "CANONICAL_FIELD_UNKNOWN";
    public const string FieldAmbiguous = "CANONICAL_FIELD_AMBIGUOUS";
    public const string FieldForbiddenSecret = "CANONICAL_FIELD_FORBIDDEN_SECRET";
    public const string FieldUnitMismatch = "CANONICAL_FIELD_UNIT_MISMATCH";
    public const string FieldTypeMismatch = "CANONICAL_FIELD_TYPE_MISMATCH";
    public const string FieldLossyCoercion = "CANONICAL_FIELD_LOSSY_COERCION";
    public const string FieldOutOfRange = "CANONICAL_FIELD_OUT_OF_RANGE";
    public const string FieldMaxLengthExceeded = "CANONICAL_FIELD_MAX_LENGTH_EXCEEDED";
    public const string FieldScaleExceeded = "CANONICAL_FIELD_SCALE_EXCEEDED";
    public const string TimestampNotUtc = "CANONICAL_TIMESTAMP_NOT_UTC";
    public const string TimestampInvalid = "CANONICAL_TIMESTAMP_INVALID";
    public const string ReferenceDataInvalid = "CANONICAL_REFERENCE_DATA_INVALID";
    public const string EmailInvalid = "CANONICAL_EMAIL_INVALID";
    public const string PhoneInvalid = "CANONICAL_PHONE_INVALID";
    public const string PhoneRegionRequired = "CANONICAL_PHONE_REGION_REQUIRED";
    public const string EnumInvalid = "CANONICAL_ENUM_INVALID";
    public const string MaskedSentinelRejected = "CANONICAL_MASKED_SENTINEL_REJECTED";
    public const string ExternalIdentifierInvalid = "CANONICAL_EXTERNAL_ID_INVALID";
    public const string ValidationFailed = "CANONICAL_VALIDATION_FAILED";
}

/// <summary>
/// Redacted validation issue attached to a specific canonical field or envelope metadata key.
/// </summary>
public sealed record CanonicalFieldIssue(string FieldKey, string Code, string Message);

/// <summary>
/// Strongly typed validated value produced for one canonical field.
/// </summary>
public sealed record CanonicalValidatedValue(
    string FieldKey,
    CanonicalFieldKind Kind,
    object? Value
)
{
    /// <summary>Exact declared numeric unit, if present. Values are never converted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Unit { get; init; }
}

/// <summary>
/// Immutable validated canonical payload emitted strictly when all contract, version, UTC,
/// redaction, and zero-lossy-coercion checks succeed.
/// </summary>
public sealed record CanonicalValidatedRecord(
    Guid TenantId,
    string ContractKey,
    CanonicalContractVersion ContractVersion,
    CanonicalSourceVersion Source,
    IReadOnlyList<CanonicalExternalIdentifier> ExternalIdentifiers,
    IReadOnlyDictionary<string, CanonicalValidatedValue> Values,
    DateTime ValidatedAtUtc,
    DateTime? CapturedAtUtc
);

/// <summary>
/// Full deterministic validation output including all sorted redacted field issues.
/// </summary>
public sealed record CanonicalMappingValidationOutput(
    bool IsValid,
    CanonicalValidatedRecord? Record,
    IReadOnlyList<CanonicalFieldIssue> Issues
);

/// <summary>
/// Pure validator verifying inbound canonical envelopes against versioned <see cref="CanonicalEntityContract"/> definitions.
/// </summary>
public interface ICanonicalMappingValidator
{
    /// <summary>
    /// Validates an envelope and returns <see cref="Result{TValue}"/> without throwing for validation failures.
    /// </summary>
    Result<CanonicalValidatedRecord> Validate(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        DateTime utcNow
    );

    /// <summary>
    /// Validates an envelope and returns all deterministically sorted redacted field issues.
    /// </summary>
    CanonicalMappingValidationOutput ValidateDetailed(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        DateTime utcNow
    );
}

/// <summary>
/// Pure, stateless, deterministic canonical mapping validator enforcing explicit source-version checks,
/// strict JSON typing with zero lossy coercion, UTC timestamp discipline, and secret-field exclusion.
/// </summary>
public sealed class CanonicalMappingValidator : ICanonicalMappingValidator
{
    private static readonly string[] StrictOffsetTimestampFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ssK",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
    ];

    /// <inheritdoc />
    public Result<CanonicalValidatedRecord> Validate(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        DateTime utcNow
    )
    {
        var output = ValidateDetailed(envelope, contract, utcNow);
        if (output.IsValid && output.Record is not null)
            return Result.Success(output.Record);

        if (output.Issues.Count == 1)
        {
            var single = output.Issues[0];
            return Result.Failure<CanonicalValidatedRecord>(
                Error.Validation(single.Code, CanonicalDiagnosticSanitizer.SanitizeSummaryText(single.Message))
            );
        }

        var preview = string.Join(
            "; ",
            output.Issues.Take(5).Select(i => $"{i.Code} ({i.FieldKey})")
        );
        var summary = CanonicalDiagnosticSanitizer.SanitizeSummaryText(
            $"Canonical validation failed ({output.Issues.Count} issues): {preview}."
        );

        return Result.Failure<CanonicalValidatedRecord>(
            Error.Validation(CanonicalContractErrorCodes.ValidationFailed, summary)
        );
    }

    /// <inheritdoc />
    public CanonicalMappingValidationOutput ValidateDetailed(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        DateTime utcNow
    ) => ValidateDetailed(envelope, contract, utcNow, null);

    // Exact identities stay inside the review call. Diagnostic keys may be redacted
    // or shared between descriptors and must never be interpreted as edit grants.
    internal static CanonicalMappingValidationOutput ValidateDetailed(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        DateTime utcNow,
        HashSet<string>? invalidFields
    )
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(contract);

        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("utcNow must carry DateTimeKind.Utc.", nameof(utcNow));

        var issues = new List<CanonicalFieldIssue>();

        ValidateEnvelopeAndContractHeader(envelope, contract, issues, out var descriptorsByKey);

        var validatedValues = new Dictionary<string, CanonicalValidatedValue>(
            StringComparer.OrdinalIgnoreCase
        );

        if (descriptorsByKey is not null)
        {
            var envelopeLookup = BuildEnvelopeFieldIndex(
                envelope.Fields,
                descriptorsByKey,
                contract,
                issues,
                out var ambiguousKeys
            );

            foreach (var descriptor in descriptorsByKey.Values.OrderBy(d => d.FieldKey, StringComparer.Ordinal))
            {
                var safeKey = CanonicalDiagnosticSanitizer.SanitizeFieldKey(descriptor.FieldKey);
                if (
                    CanonicalDiagnosticSanitizer.IsForbiddenSecretField(descriptor.FieldKey)
                    || descriptor.Sensitivity == CanonicalSensitivityLevel.SecretCredential
                )
                {
                    issues.Add(
                        new CanonicalFieldIssue(
                            safeKey,
                            CanonicalContractErrorCodes.FieldForbiddenSecret,
                            $"Field '{safeKey}' is classified as secret material and cannot be mapped."
                        )
                    );
                    continue;
                }

                if (ambiguousKeys.Contains(descriptor.FieldKey))
                    continue;

                if (!envelopeLookup.TryGetValue(descriptor.FieldKey, out var element))
                {
                    if (descriptor.IsRequired)
                    {
                        invalidFields?.Add(descriptor.FieldKey);
                        issues.Add(
                            new CanonicalFieldIssue(
                                safeKey,
                                CanonicalContractErrorCodes.FieldMissing,
                                $"Required field '{safeKey}' is missing."
                            )
                        );
                    }

                    continue;
                }

                if (element.ValueKind == JsonValueKind.Undefined)
                {
                    if (descriptor.IsRequired)
                    {
                        invalidFields?.Add(descriptor.FieldKey);
                        issues.Add(
                            new CanonicalFieldIssue(
                                safeKey,
                                CanonicalContractErrorCodes.FieldMissing,
                                $"Required field '{safeKey}' is undefined."
                            )
                        );
                    }

                    continue;
                }

                if (element.ValueKind == JsonValueKind.Null)
                {
                    if (!descriptor.IsNullable)
                    {
                        invalidFields?.Add(descriptor.FieldKey);
                        issues.Add(
                            new CanonicalFieldIssue(
                                safeKey,
                                CanonicalContractErrorCodes.FieldNullNotAllowed,
                                $"Field '{safeKey}' does not allow null values."
                            )
                        );
                        continue;
                    }

                    validatedValues[descriptor.FieldKey] = new CanonicalValidatedValue(
                        descriptor.FieldKey,
                        descriptor.Kind,
                        null
                    ) { Unit = descriptor.Unit };
                    continue;
                }

                if (descriptor.Unit is string expectedUnit)
                {
                    // Exactly two distinct members prevent duplicate keys from selecting a winner.
                    if (
                        element.ValueKind != JsonValueKind.Object
                        || !element.TryGetProperty("unit", out var unit)
                        || unit.ValueKind != JsonValueKind.String
                        || !unit.ValueEquals(expectedUnit)
                        || !element.TryGetProperty("value", out var magnitude)
                        || element.EnumerateObject().Skip(2).Any()
                    )
                    {
                        invalidFields?.Add(descriptor.FieldKey);
                        issues.Add(
                            new CanonicalFieldIssue(
                                safeKey,
                                CanonicalContractErrorCodes.FieldUnitMismatch,
                                $"Field '{safeKey}' requires a value with its exact declared unit."
                            )
                        );
                        continue;
                    }
                    element = magnitude;
                }

                var before = issues.Count;
                if (TryValidateFieldValue(descriptor, safeKey, element, issues, out var typedValue))
                {
                    validatedValues[descriptor.FieldKey] = new CanonicalValidatedValue(
                        descriptor.FieldKey,
                        descriptor.Kind,
                        typedValue
                    ) { Unit = descriptor.Unit };
                }
                else if (issues.Count > before && issues[^1].Code is not (
                    CanonicalContractErrorCodes.FieldForbiddenSecret or CanonicalContractErrorCodes.ContractInvalid
                ))
                {
                    invalidFields?.Add(descriptor.FieldKey);
                }
            }
        }

        if (issues.Count > 0)
        {
            var sorted = issues
                .OrderBy(i => i.FieldKey, StringComparer.Ordinal)
                .ThenBy(i => i.Code, StringComparer.Ordinal)
                .ThenBy(i => i.Message, StringComparer.Ordinal)
                .ToArray();

            return new CanonicalMappingValidationOutput(false, null, sorted);
        }

        var record = new CanonicalValidatedRecord(
            envelope.TenantId,
            contract.ContractKey,
            contract.ContractVersion,
            envelope.Source,
            envelope.ExternalIdentifiers?.ToArray() ?? [],
            validatedValues,
            DateTime.SpecifyKind(utcNow, DateTimeKind.Utc),
            envelope.CapturedAtUtc
        );

        return new CanonicalMappingValidationOutput(true, record, []);
    }

    private static void ValidateEnvelopeAndContractHeader(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        List<CanonicalFieldIssue> issues,
        out Dictionary<string, CanonicalFieldSemanticDescriptor>? descriptorsByKey
    )
    {
        descriptorsByKey = null;

        if (envelope.TenantId == Guid.Empty)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    "tenantId",
                    CanonicalContractErrorCodes.TenantRequired,
                    "A non-empty tenantId is required."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(contract.ContractKey) || !contract.ContractVersion.IsValid)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    "contract",
                    CanonicalContractErrorCodes.ContractInvalid,
                    "Canonical entity contract key or semantic version is invalid."
                )
            );
            return;
        }

        var fieldsMap = new Dictionary<string, CanonicalFieldSemanticDescriptor>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var descriptor in contract.Fields ?? [])
        {
            if (string.IsNullOrWhiteSpace(descriptor.FieldKey))
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        "contract.fields",
                        CanonicalContractErrorCodes.ContractInvalid,
                        "Canonical entity contract contains a blank field key."
                    )
                );
                return;
            }

            if (!fieldsMap.TryAdd(descriptor.FieldKey, descriptor))
            {
                var safeKey = CanonicalDiagnosticSanitizer.SanitizeFieldKey(descriptor.FieldKey);
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.ContractInvalid,
                        $"Canonical entity contract declares duplicate field key '{safeKey}'."
                    )
                );
                return;
            }

            if (
                !Enum.IsDefined(descriptor.Kind)
                || (
                    descriptor.Unit is string unit
                    && (
                        descriptor.Kind is not (CanonicalFieldKind.WholeNumber or CanonicalFieldKind.DecimalNumber)
                        || string.IsNullOrWhiteSpace(unit)
                        || unit != unit.Trim()
                        || unit.Any(char.IsControl)
                    )
                )
                || descriptor.MaxLength is < 0
                || descriptor.MaxDecimalScale is < 0
                || (
                    descriptor.MinDecimal.HasValue
                    && descriptor.MaxDecimal.HasValue
                    && descriptor.MinDecimal.Value > descriptor.MaxDecimal.Value
                )
                || (
                    descriptor.Kind == CanonicalFieldKind.EnumValue
                    && descriptor.AllowedValues is not { Count: > 0 }
                )
            )
            {
                var safeKey = CanonicalDiagnosticSanitizer.SanitizeFieldKey(descriptor.FieldKey);
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.ContractInvalid,
                        $"Canonical field descriptor '{safeKey}' has invalid constraints."
                    )
                );
                return;
            }
        }

        descriptorsByKey = fieldsMap;

        if (!string.Equals(envelope.TargetContractKey, contract.ContractKey, StringComparison.Ordinal))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    "targetContractKey",
                    CanonicalContractErrorCodes.ContractMismatch,
                    "Envelope targetContractKey does not match the expected contract."
                )
            );
        }

        if (
            envelope.Source is null
            || string.IsNullOrWhiteSpace(envelope.Source.SourceSystem)
            || string.IsNullOrWhiteSpace(envelope.Source.SchemaName)
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    "source",
                    CanonicalContractErrorCodes.SourceUnsupported,
                    "Envelope source system and schema name are required."
                )
            );
        }
        else
        {
            var sourceSystem = envelope.Source.SourceSystem.Trim();
            if (
                contract.SupportedSourceSystems is { Count: > 0 }
                && !contract.SupportedSourceSystems.Any(s =>
                    string.Equals(s, sourceSystem, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                var safeSource = CanonicalDiagnosticSanitizer.OpaqueToken(sourceSystem);
                issues.Add(
                    new CanonicalFieldIssue(
                        "source.sourceSystem",
                        CanonicalContractErrorCodes.SourceUnsupported,
                        $"Source system '{safeSource}' is not authorized for this contract."
                    )
                );
            }

            if (!envelope.Source.ContractVersion.IsValid)
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        "source.contractVersion",
                        CanonicalContractErrorCodes.SourceVersionInvalid,
                        "Source contractVersion must contain non-negative Major.Minor.Patch segments."
                    )
                );
            }
            else if (
                !envelope.Source.ContractVersion.IsCompatibleWith(
                    contract.ContractVersion,
                    contract.VersionCompatibility
                )
            )
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        "source.contractVersion",
                        CanonicalContractErrorCodes.SourceVersionIncompatible,
                        $"Source contractVersion '{envelope.Source.ContractVersion}' is incompatible with contract version '{contract.ContractVersion}' ({contract.VersionCompatibility})."
                    )
                );
            }
        }

        if (envelope.CapturedAtUtc.HasValue && envelope.CapturedAtUtc.Value.Kind != DateTimeKind.Utc)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    "capturedAtUtc",
                    CanonicalContractErrorCodes.TimestampNotUtc,
                    "capturedAtUtc must carry DateTimeKind.Utc."
                )
            );
        }
    }

    private static Dictionary<string, JsonElement> BuildEnvelopeFieldIndex(
        IReadOnlyDictionary<string, JsonElement>? rawFields,
        Dictionary<string, CanonicalFieldSemanticDescriptor> descriptorsByKey,
        CanonicalEntityContract contract,
        List<CanonicalFieldIssue> issues,
        out HashSet<string> ambiguousKeys
    )
    {
        var index = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        ambiguousKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (rawFields is null)
            return index;

        foreach (var pair in rawFields.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var safeKey = descriptorsByKey.TryGetValue(pair.Key, out var declared)
                ? CanonicalDiagnosticSanitizer.SanitizeFieldKey(declared.FieldKey)
                : CanonicalDiagnosticSanitizer.OpaqueToken(pair.Key);
            if (!index.TryAdd(pair.Key, pair.Value))
            {
                if (ambiguousKeys.Add(pair.Key))
                {
                    issues.Add(
                        new CanonicalFieldIssue(
                            safeKey,
                            CanonicalContractErrorCodes.FieldAmbiguous,
                            $"Field '{safeKey}' appears more than once with conflicting casing."
                        )
                    );
                }

                continue;
            }

            if (declared is not null)
                continue;

            if (CanonicalDiagnosticSanitizer.IsForbiddenSecretField(pair.Key))
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.FieldForbiddenSecret,
                        $"Field '{safeKey}' is forbidden secret material and cannot enter canonical mapping."
                    )
                );
                continue;
            }

            if (!contract.AllowUnknownFields)
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.FieldUnknown,
                        $"Field '{safeKey}' is not declared by contract '{contract.ContractKey}'."
                    )
                );
            }
        }

        return index;
    }

    private static bool ContainsSecretProperty(JsonElement root)
    {
        var pending = new Stack<JsonElement>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in current.EnumerateObject())
                {
                    if (CanonicalDiagnosticSanitizer.IsForbiddenSecretField(property.Name))
                        return true;

                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                        pending.Push(property.Value);
                }
            }
            else if (current.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in current.EnumerateArray())
                {
                    if (item.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                        pending.Push(item);
                }
            }
        }

        return false;
    }

    private static bool TryValidateFieldValue(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;

        if (
            element.ValueKind == JsonValueKind.String
            && descriptor.MaxLength is int maxLength
            && element.GetString()!.Length > maxLength
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldMaxLengthExceeded,
                    $"Field '{safeKey}' exceeds maximum length {maxLength}."
                )
            );
            return false;
        }

        switch (descriptor.Kind)
        {
            case CanonicalFieldKind.Text:
                return TryValidateText(descriptor, safeKey, element, allowEmpty: true, issues, out value);

            case CanonicalFieldKind.ExternalIdentifier:
                return TryValidateText(descriptor, safeKey, element, allowEmpty: false, issues, out value);

            case CanonicalFieldKind.WholeNumber:
                return TryValidateWholeNumber(descriptor, safeKey, element, issues, out value);

            case CanonicalFieldKind.DecimalNumber:
                return TryValidateDecimalNumber(descriptor, safeKey, element, issues, out value);

            case CanonicalFieldKind.Boolean:
                if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    issues.Add(TypeMismatch(safeKey, descriptor.Kind, element.ValueKind));
                    return false;
                }

                value = element.GetBoolean();
                return true;

            case CanonicalFieldKind.UtcTimestamp:
                return TryValidateUtcTimestamp(safeKey, element, issues, out value);

            case CanonicalFieldKind.CalendarDate:
                return TryValidateCalendarDate(safeKey, element, issues, out value);

            case CanonicalFieldKind.Uuid:
                return TryValidateUuid(safeKey, element, issues, out value);

            case CanonicalFieldKind.CurrencyCode:
                return TryValidateCurrencyCode(safeKey, element, issues, out value);

            case CanonicalFieldKind.CountryCode:
                return TryValidateCountryCode(safeKey, element, issues, out value);

            case CanonicalFieldKind.LanguageCode:
                return TryValidateLanguageCode(safeKey, element, issues, out value);

            case CanonicalFieldKind.Email:
                return TryValidateEmail(descriptor, safeKey, element, issues, out value);

            case CanonicalFieldKind.Phone:
                return TryValidatePhone(descriptor, safeKey, element, issues, out value);

            case CanonicalFieldKind.EnumValue:
                return TryValidateEnum(descriptor, safeKey, element, issues, out value);

            case CanonicalFieldKind.StructuredObject:
            case CanonicalFieldKind.StructuredArray:
                var expected = descriptor.Kind == CanonicalFieldKind.StructuredObject
                    ? JsonValueKind.Object
                    : JsonValueKind.Array;
                if (element.ValueKind != expected)
                {
                    issues.Add(TypeMismatch(safeKey, descriptor.Kind, element.ValueKind));
                    return false;
                }

                if (ContainsSecretProperty(element))
                {
                    issues.Add(
                        new CanonicalFieldIssue(
                            safeKey,
                            CanonicalContractErrorCodes.FieldForbiddenSecret,
                            $"Field '{safeKey}' contains forbidden secret material."
                        )
                    );
                    return false;
                }

                value = element.Clone();
                return true;

            default:
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.ContractInvalid,
                        $"Field '{safeKey}' declares an unsupported canonical field kind."
                    )
                );
                return false;
        }
    }

    private static bool TryValidateText(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        bool allowEmpty,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, descriptor.Kind, element.ValueKind));
            return false;
        }

        var text = element.GetString() ?? string.Empty;
        if (text.Contains('\0', StringComparison.Ordinal))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldTypeMismatch,
                    $"Field '{safeKey}' contains invalid null-byte control characters."
                )
            );
            return false;
        }

        if (SpreadsheetValueNormalizer.LooksLikeMaskedSentinel(text))
        {
            issues.Add(MaskedSentinel(safeKey));
            return false;
        }

        if (!allowEmpty && string.IsNullOrWhiteSpace(text))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.ExternalIdentifierInvalid,
                    $"External identifier field '{safeKey}' cannot be empty or whitespace."
                )
            );
            return false;
        }

        value = text;
        return true;
    }

    private static bool TryValidateWholeNumber(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.Number)
        {
            issues.Add(TypeMismatch(safeKey, descriptor.Kind, element.ValueKind));
            return false;
        }

        var raw = element.GetRawText();
        if (
            raw.Contains('.', StringComparison.Ordinal)
            || raw.Contains('e', StringComparison.Ordinal)
            || raw.Contains('E', StringComparison.Ordinal)
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldLossyCoercion,
                    $"Field '{safeKey}' rejected fractional or exponential numeric notation for WholeNumber."
                )
            );
            return false;
        }

        if (
            !long.TryParse(
                raw,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var longValue
            )
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldOutOfRange,
                    $"Field '{safeKey}' exceeds Int64 range."
                )
            );
            return false;
        }

        decimal asDecimal = longValue;
        if (
            (descriptor.MinDecimal.HasValue && asDecimal < descriptor.MinDecimal.Value)
            || (descriptor.MaxDecimal.HasValue && asDecimal > descriptor.MaxDecimal.Value)
        )
        {
            issues.Add(OutOfRange(safeKey, descriptor));
            return false;
        }

        value = longValue;
        return true;
    }

    // JSON already guarantees a valid decimal lexeme. Ignore only trailing fractional
    // zeros and the sign of zero, so decimal.TryParse cannot silently round input.
    private static string NormalizeFixedPoint(string number)
    {
        var normalized = number.Contains('.', StringComparison.Ordinal)
            ? number.TrimEnd('0').TrimEnd('.')
            : number;
        return normalized == "-0" ? "0" : normalized;
    }

    private static bool TryValidateDecimalNumber(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.Number)
        {
            issues.Add(TypeMismatch(safeKey, descriptor.Kind, element.ValueKind));
            return false;
        }

        var raw = element.GetRawText();
        if (raw.Contains('e', StringComparison.Ordinal) || raw.Contains('E', StringComparison.Ordinal))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldLossyCoercion,
                    $"Field '{safeKey}' rejected exponential notation for DecimalNumber."
                )
            );
            return false;
        }

        if (
            !decimal.TryParse(
                raw,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var decimalValue
            )
            || !string.Equals(
                NormalizeFixedPoint(raw),
                NormalizeFixedPoint(decimalValue.ToString(CultureInfo.InvariantCulture)),
                StringComparison.Ordinal
            )
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldLossyCoercion,
                    $"Field '{safeKey}' cannot be parsed losslessly as a decimal value."
                )
            );
            return false;
        }

        if (descriptor.MaxDecimalScale.HasValue)
        {
            var dotIdx = raw.IndexOf('.', StringComparison.Ordinal);
            var fractionalDigits = dotIdx >= 0 ? raw.Length - dotIdx - 1 : 0;
            if (fractionalDigits > descriptor.MaxDecimalScale.Value)
            {
                issues.Add(
                    new CanonicalFieldIssue(
                        safeKey,
                        CanonicalContractErrorCodes.FieldScaleExceeded,
                        $"Field '{safeKey}' exceeds maximum fractional scale {descriptor.MaxDecimalScale.Value}."
                    )
                );
                return false;
            }
        }

        if (
            (descriptor.MinDecimal.HasValue && decimalValue < descriptor.MinDecimal.Value)
            || (descriptor.MaxDecimal.HasValue && decimalValue > descriptor.MaxDecimal.Value)
        )
        {
            issues.Add(OutOfRange(safeKey, descriptor));
            return false;
        }

        value = decimalValue;
        return true;
    }

    private static bool TryValidateUtcTimestamp(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.UtcTimestamp, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (!HasExplicitUtcOrOffsetDesignator(raw))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.TimestampNotUtc,
                    $"Timestamp field '{safeKey}' must specify an explicit UTC 'Z' or numeric offset."
                )
            );
            return false;
        }

        var parseInput = raw.EndsWith('z') ? string.Concat(raw.AsSpan(0, raw.Length - 1), "Z") : raw;
        if (
            !DateTimeOffset.TryParseExact(
                parseInput,
                StrictOffsetTimestampFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dto
            )
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.TimestampInvalid,
                    $"Timestamp field '{safeKey}' is not a valid ISO 8601 / RFC 3339 timestamp."
                )
            );
            return false;
        }

        value = DateTime.SpecifyKind(dto.UtcDateTime, DateTimeKind.Utc);
        return true;
    }

    private static bool TryValidateCalendarDate(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.CalendarDate, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (
            raw.Contains('T', StringComparison.OrdinalIgnoreCase)
            || raw.Contains(':', StringComparison.Ordinal)
            || raw.Contains('Z', StringComparison.OrdinalIgnoreCase)
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldLossyCoercion,
                    $"Date field '{safeKey}' rejected a timestamp value to avoid truncating time."
                )
            );
            return false;
        }

        if (
            !DateOnly.TryParseExact(
                raw,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date
            )
        )
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldTypeMismatch,
                    $"Date field '{safeKey}' must match strict yyyy-MM-dd format."
                )
            );
            return false;
        }

        value = date;
        return true;
    }

    private static bool TryValidateUuid(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.Uuid, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (!Guid.TryParseExact(raw, "D", out var guid))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldTypeMismatch,
                    $"Field '{safeKey}' must be a canonical hyphenated GUID."
                )
            );
            return false;
        }

        value = guid;
        return true;
    }

    private static bool TryValidateCurrencyCode(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.CurrencyCode, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        var currency = Iso4217.ByCode(raw);
        if (currency is null)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.ReferenceDataInvalid,
                    $"Field '{safeKey}' is not an active ISO 4217 alpha-3 currency code."
                )
            );
            return false;
        }

        value = currency.Code;
        return true;
    }

    private static bool TryValidateCountryCode(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.CountryCode, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        var country = Iso3166.ByAlpha2(raw);
        if (country is null)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.ReferenceDataInvalid,
                    $"Field '{safeKey}' is not an assigned ISO 3166-1 alpha-2 country code."
                )
            );
            return false;
        }

        value = country.Alpha2;
        return true;
    }

    private static bool TryValidateLanguageCode(
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.LanguageCode, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        var language = Bcp47.BySubtag(raw);
        if (language is null)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.ReferenceDataInvalid,
                    $"Field '{safeKey}' is not a registered non-deprecated BCP 47 two-letter language subtag."
                )
            );
            return false;
        }

        value = language.Subtag;
        return true;
    }

    private static bool TryValidateEmail(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.Email, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (SpreadsheetValueNormalizer.LooksLikeMaskedSentinel(raw))
        {
            issues.Add(MaskedSentinel(safeKey));
            return false;
        }

        if (!ContactSearchNormalizer.TryNormalizeEmail(raw, out var normalized))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.EmailInvalid,
                    $"Field '{safeKey}' is not a valid email address."
                )
            );
            return false;
        }

        value = normalized;
        return true;
    }

    private static bool TryValidatePhone(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.Phone, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (SpreadsheetValueNormalizer.LooksLikeMaskedSentinel(raw))
        {
            issues.Add(MaskedSentinel(safeKey));
            return false;
        }

        if (SpreadsheetValueNormalizer.LooksLikeScientificNotation(raw))
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.FieldLossyCoercion,
                    $"Phone field '{safeKey}' rejected scientific notation corruption."
                )
            );
            return false;
        }

        var normalized = ContactSearchNormalizer.NormalizePhone(raw, descriptor.DefaultRegionCode);
        if (normalized.Status == PhoneSearchNormalizationStatus.RegionRequired)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.PhoneRegionRequired,
                    $"Phone field '{safeKey}' requires an explicit ISO 3166-1 alpha-2 region."
                )
            );
            return false;
        }

        if (normalized.Status != PhoneSearchNormalizationStatus.RegionScopedDigits)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.PhoneInvalid,
                    $"Phone field '{safeKey}' is invalid or exceeds bounded digit limits."
                )
            );
            return false;
        }

        value = normalized;
        return true;
    }

    private static bool TryValidateEnum(
        CanonicalFieldSemanticDescriptor descriptor,
        string safeKey,
        JsonElement element,
        List<CanonicalFieldIssue> issues,
        out object? value
    )
    {
        value = null;
        if (element.ValueKind != JsonValueKind.String)
        {
            issues.Add(TypeMismatch(safeKey, CanonicalFieldKind.EnumValue, element.ValueKind));
            return false;
        }

        var raw = element.GetString() ?? string.Empty;
        if (SpreadsheetValueNormalizer.LooksLikeMaskedSentinel(raw))
        {
            issues.Add(MaskedSentinel(safeKey));
            return false;
        }

        var comparison = descriptor.RejectLossyCoercion
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        var match = descriptor.AllowedValues?.FirstOrDefault(v =>
            string.Equals(v, raw, comparison)
        );
        if (match is null)
        {
            issues.Add(
                new CanonicalFieldIssue(
                    safeKey,
                    CanonicalContractErrorCodes.EnumInvalid,
                    $"Field '{safeKey}' contains a value outside the declared enum set."
                )
            );
            return false;
        }

        value = match;
        return true;
    }

    private static bool HasExplicitUtcOrOffsetDesignator(string raw)
    {
        if (raw.Length < 20)
            return false;

        if (raw[^1] is 'Z' or 'z')
            return true;

        return raw.Length >= 25
            && raw[^6] is '+' or '-'
            && char.IsAsciiDigit(raw[^5])
            && char.IsAsciiDigit(raw[^4])
            && raw[^3] == ':'
            && char.IsAsciiDigit(raw[^2])
            && char.IsAsciiDigit(raw[^1]);
    }

    private static CanonicalFieldIssue TypeMismatch(
        string safeKey,
        CanonicalFieldKind expectedKind,
        JsonValueKind actualKind
    ) =>
        new(
            safeKey,
            CanonicalContractErrorCodes.FieldTypeMismatch,
            $"Field '{safeKey}' expected {expectedKind}, received {actualKind}."
        );

    private static CanonicalFieldIssue OutOfRange(
        string safeKey,
        CanonicalFieldSemanticDescriptor descriptor
    ) =>
        new(
            safeKey,
            CanonicalContractErrorCodes.FieldOutOfRange,
            $"Field '{safeKey}' is outside allowed range [{descriptor.MinDecimal?.ToString(CultureInfo.InvariantCulture) ?? "-inf"}..{descriptor.MaxDecimal?.ToString(CultureInfo.InvariantCulture) ?? "+inf"}]."
        );

    private static CanonicalFieldIssue MaskedSentinel(string safeKey) =>
        new(
            safeKey,
            CanonicalContractErrorCodes.MaskedSentinelRejected,
            $"Field '{safeKey}' rejected a redacted placeholder sentinel."
        );
}

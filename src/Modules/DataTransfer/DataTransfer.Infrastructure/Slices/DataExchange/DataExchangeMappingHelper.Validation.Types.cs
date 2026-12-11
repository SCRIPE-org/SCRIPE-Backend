using System.Globalization;
using System.Net.Mail;
using Core.Application.DataExchange;

namespace DataTransfer.Infrastructure.Services;

internal static partial class DataExchangeMappingHelper
{
    private static bool TryValidateAndFormatValue(
        string sheetName,
        int rowNumber,
        DataExchangeColumnDescriptor col,
        DataExchangeColumnMapping mapping,
        string cleanValue,
        DataExchangeImportMode mode,
        Dictionary<string, string?> normalizedValues,
        List<DataExchangeRowValidationError> errors,
        string? defaultTimeZoneId = null
    )
    {
        switch (col.DataType)
        {
            case DataExchangeColumnType.Int:
                if (
                    !SpreadsheetValueNormalizer.TryParseInt64Strict(
                        cleanValue,
                        mapping.Transform,
                        out var intVal
                    )
                )
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "INVALID_INTEGER",
                            $"Value '{cleanValue}' in '{col.DisplayNameEn}' is not a valid whole number."
                        )
                    );
                    return false;
                }
                if (
                    (col.MinValue.HasValue && intVal < col.MinValue.Value)
                    || (col.MaxValue.HasValue && intVal > col.MaxValue.Value)
                )
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "OUT_OF_RANGE",
                            $"Value '{intVal}' in '{col.DisplayNameEn}' is outside allowed range [{col.MinValue}..{col.MaxValue}]."
                        )
                    );
                    return false;
                }
                normalizedValues[col.Key] = intVal.ToString(CultureInfo.InvariantCulture);
                return true;

            case DataExchangeColumnType.Decimal:
                if (
                    !SpreadsheetValueNormalizer.TryParseDecimalStrict(
                        cleanValue,
                        mapping.Transform,
                        out var decVal
                    )
                )
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "INVALID_DECIMAL",
                            $"Value '{cleanValue}' in '{col.DisplayNameEn}' is not a valid decimal number."
                        )
                    );
                    return false;
                }
                if (
                    (col.MinValue.HasValue && decVal < col.MinValue.Value)
                    || (col.MaxValue.HasValue && decVal > col.MaxValue.Value)
                )
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "OUT_OF_RANGE",
                            $"Value '{decVal}' in '{col.DisplayNameEn}' is outside allowed range [{col.MinValue}..{col.MaxValue}]."
                        )
                    );
                    return false;
                }
                normalizedValues[col.Key] = decVal.ToString(CultureInfo.InvariantCulture);
                return true;

            case DataExchangeColumnType.Bool:
                if (!SpreadsheetValueNormalizer.TryParseBooleanStrict(cleanValue, out var boolVal))
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "INVALID_BOOLEAN",
                            $"Value '{cleanValue}' in '{col.DisplayNameEn}' is not a recognized boolean (true/false/yes/no/1/0)."
                        )
                    );
                    return false;
                }
                normalizedValues[col.Key] = boolVal ? "true" : "false";
                return true;

            case DataExchangeColumnType.Date:
            case DataExchangeColumnType.DateTime:
                var effectiveTimeZoneId = !string.IsNullOrWhiteSpace(
                    mapping.Transform?.SourceTimeZoneId
                )
                    ? mapping.Transform.SourceTimeZoneId
                    : defaultTimeZoneId;
                if (
                    !SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
                        cleanValue,
                        mapping.Transform?.DateFormat,
                        effectiveTimeZoneId,
                        out var utcDt
                    )
                )
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "INVALID_DATE",
                            $"Value '{cleanValue}' in '{col.DisplayNameEn}' is not a valid date/timestamp."
                        )
                    );
                    return false;
                }
                normalizedValues[col.Key] = utcDt.ToString("O");
                return true;

            case DataExchangeColumnType.Enum:
                return TryValidateEnum(
                    sheetName,
                    rowNumber,
                    col,
                    cleanValue,
                    normalizedValues,
                    errors
                );

            case DataExchangeColumnType.Email:
                return TryValidateEmail(
                    sheetName,
                    rowNumber,
                    col,
                    mapping,
                    cleanValue,
                    normalizedValues,
                    errors
                );

            case DataExchangeColumnType.Phone:
                return TryValidatePhone(
                    sheetName,
                    rowNumber,
                    col,
                    mapping,
                    cleanValue,
                    normalizedValues,
                    errors
                );

            case DataExchangeColumnType.Lookup:
                if (SpreadsheetValueNormalizer.LooksLikeRawGuid(cleanValue))
                {
                    errors.Add(
                        new DataExchangeRowValidationError(
                            rowNumber,
                            sheetName,
                            col.Key,
                            "RAW_GUID_NOT_ALLOWED",
                            $"Lookup '{col.DisplayNameEn}' must reference a natural key (name, code, or external key), never a raw internal GUID."
                        )
                    );
                    return false;
                }
                normalizedValues[col.Key] = SpreadsheetValueNormalizer
                    .NormalizeDigits(cleanValue)
                    .Trim();
                return true;

            default:
                return TryValidateStringOrMultiValue(
                    sheetName,
                    rowNumber,
                    col,
                    mapping,
                    cleanValue,
                    mode,
                    normalizedValues,
                    errors
                );
        }
    }

    private static bool TryValidateEnum(
        string sheetName,
        int rowNumber,
        DataExchangeColumnDescriptor col,
        string cleanValue,
        Dictionary<string, string?> normalizedValues,
        List<DataExchangeRowValidationError> errors
    )
    {
        if (col.AllowedValues is not { Count: > 0 })
        {
            normalizedValues[col.Key] = cleanValue;
            return true;
        }

        var matchedEnum = col.AllowedValues.FirstOrDefault(v =>
            string.Equals(v, cleanValue, StringComparison.OrdinalIgnoreCase)
        );
        if (matchedEnum is null)
        {
            var normalizedTokenKey = SpreadsheetValueNormalizer.NormalizeTokenKey(cleanValue);
            if (!string.IsNullOrEmpty(normalizedTokenKey))
            {
                matchedEnum = col.AllowedValues.FirstOrDefault(v =>
                    string.Equals(
                        SpreadsheetValueNormalizer.NormalizeTokenKey(v),
                        normalizedTokenKey,
                        StringComparison.Ordinal
                    )
                );
            }
        }

        if (matchedEnum is null)
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    rowNumber,
                    sheetName,
                    col.Key,
                    "INVALID_ENUM_VALUE",
                    $"Value '{cleanValue}' in '{col.DisplayNameEn}' must be one of: {string.Join(", ", col.AllowedValues)}."
                )
            );
            return false;
        }

        normalizedValues[col.Key] = matchedEnum;
        return true;
    }

    private static bool TryValidateEmail(
        string sheetName,
        int rowNumber,
        DataExchangeColumnDescriptor col,
        DataExchangeColumnMapping mapping,
        string cleanValue,
        Dictionary<string, string?> normalizedValues,
        List<DataExchangeRowValidationError> errors
    )
    {
        var shouldNormalizeEmail = mapping.Transform?.NormalizeEmailAddress ?? true;
        var candidateEmail = shouldNormalizeEmail
            ? SpreadsheetValueNormalizer.NormalizeEmailAddress(cleanValue)
            : cleanValue.Trim();

        if (
            string.IsNullOrEmpty(candidateEmail)
            || !MailAddress.TryCreate(candidateEmail, out var parsedMail)
            || !string.Equals(
                parsedMail.Address,
                candidateEmail,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    rowNumber,
                    sheetName,
                    col.Key,
                    "INVALID_EMAIL",
                    $"Value '{cleanValue}' in '{col.DisplayNameEn}' is not a valid email address."
                )
            );
            return false;
        }

        normalizedValues[col.Key] = candidateEmail.Trim().ToLowerInvariant();
        return true;
    }

    private static bool TryValidatePhone(
        string sheetName,
        int rowNumber,
        DataExchangeColumnDescriptor col,
        DataExchangeColumnMapping mapping,
        string cleanValue,
        Dictionary<string, string?> normalizedValues,
        List<DataExchangeRowValidationError> errors
    )
    {
        var phoneDigits = SpreadsheetValueNormalizer.NormalizeDigits(cleanValue);
        if (SpreadsheetValueNormalizer.LooksLikeScientificNotation(phoneDigits))
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    rowNumber,
                    sheetName,
                    col.Key,
                    "SCIENTIFIC_NOTATION_CORRUPTION",
                    $"Phone value '{cleanValue}' appears corrupted into scientific notation by Excel."
                )
            );
            return false;
        }

        if (phoneDigits.Count(char.IsDigit) < 6)
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    rowNumber,
                    sheetName,
                    col.Key,
                    "INVALID_PHONE",
                    $"Phone value '{cleanValue}' must contain at least 6 digits."
                )
            );
            return false;
        }

        normalizedValues[col.Key] = SpreadsheetValueNormalizer.NormalizePhoneNumber(
            phoneDigits,
            mapping.Transform?.DefaultCountryDialCode
        );
        return true;
    }

    private static bool TryValidateStringOrMultiValue(
        string sheetName,
        int rowNumber,
        DataExchangeColumnDescriptor col,
        DataExchangeColumnMapping mapping,
        string cleanValue,
        DataExchangeImportMode mode,
        Dictionary<string, string?> normalizedValues,
        List<DataExchangeRowValidationError> errors
    )
    {
        if (string.IsNullOrEmpty(mapping.Transform?.MultiValueDelimiter))
        {
            normalizedValues[col.Key] = cleanValue;
            return true;
        }

        var multiValues = SpreadsheetValueNormalizer.SplitAndDeduplicateMultiValues(
            cleanValue,
            mapping.Transform.MultiValueDelimiter
        );
        if (multiValues.Count == 0)
        {
            HandleMissingOrEmptyValue(sheetName, rowNumber, col, mode, normalizedValues, errors);
            return false;
        }

        normalizedValues[col.Key] = string.Join(mapping.Transform.MultiValueDelimiter, multiValues);
        return true;
    }
}

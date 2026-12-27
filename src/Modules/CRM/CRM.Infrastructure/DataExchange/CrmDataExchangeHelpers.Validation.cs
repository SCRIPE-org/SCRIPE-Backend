using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Contact-point normalization, correlation key hashing, and column projection helpers for <see cref="CrmDataExchangeHelpers"/>.
/// </summary>
internal static partial class CrmDataExchangeHelpers
{
    public static void CollectContactPointUpdates(
        List<BatchContactPointRequestItem> target,
        Guid canonicalContactId,
        DataExchangeExecutionContext context,
        IReadOnlyDictionary<string, string?> values
    )
    {
        if (canonicalContactId == Guid.Empty)
            return;

        if (
            HasMappedField(context, "Email")
            && NormalizeEmail(GetValue(values, "Email")) is { } email
        )
            target.Add(
                new BatchContactPointRequestItem(canonicalContactId, "Email", email, IsPrimary: true)
            );

        if (
            HasMappedField(context, "Phone")
            && NormalizePhone(GetValue(values, "Phone")) is { } phone
        )
            target.Add(
                new BatchContactPointRequestItem(canonicalContactId, "Phone", phone, IsPrimary: true)
            );
    }

    public static async Task EnsureContactContactPointsAsync(
        ICrmContactDirectoryWriteFacade contactWriteFacade,
        Guid canonicalContactId,
        DataExchangeExecutionContext context,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken ct
    )
    {
        if (
            HasMappedField(context, "Email")
            && NormalizeEmail(GetValue(values, "Email")) is { } email
        )
            await contactWriteFacade.EnsureContactPointAsync(canonicalContactId, "Email", email, true, ct);

        if (
            HasMappedField(context, "Phone")
            && NormalizePhone(GetValue(values, "Phone")) is { } phone
        )
            await contactWriteFacade.EnsureContactPointAsync(canonicalContactId, "Phone", phone, true, ct);
    }

    public static bool HasMappedField(DataExchangeExecutionContext context, string key) =>
        context.MappedFields.Contains(key);

    public static string ComputeStableCorrelationKey(
        Guid tenantId,
        Guid jobId,
        string entityKey,
        int rowNumber,
        string naturalKey
    )
    {
        var raw = $"{tenantId:N}:{jobId:N}:{entityKey}:{rowNumber}:{naturalKey}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    public static DataExchangeRowValidationError Error(
        DataExchangeRowPayload row,
        string columnKey,
        string code,
        string message
    ) => new(row.RowNumber, row.SheetName, columnKey, code, message);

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

    public static void AddTransientEntityIdIfCustomFieldsRequested(
        IDictionary<string, string?> target,
        DataExchangeExportQuery query,
        Guid entityId
    )
    {
        if (
            entityId != Guid.Empty
            && query.SelectedColumns is { Count: > 0 } cols
            && cols.Any(c => c.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
        )
        {
            target[DataExchangeInternalKeys.TransientEntityId] = entityId.ToString();
        }
    }

    public static void TryAddEncryptedIdColumn(
        IDictionary<string, string?> target,
        IReadOnlySet<string>? selectedColumns,
        IReadOnlySet<string> restrictedFields,
        Core.Application.Abstractions.IIdEncryptionService? idEncryption,
        string key,
        Guid entityId
    )
    {
        if (selectedColumns is { Count: > 0 } && !selectedColumns.Contains(key))
            return;

        if (restrictedFields.Contains(key) || entityId == Guid.Empty || idEncryption is null)
        {
            target[key] = null;
            return;
        }

        target[key] = idEncryption.Encrypt(entityId);
    }

    public static bool TryResolveEntityId(
        IReadOnlyDictionary<string, string?> values,
        Core.Application.Abstractions.IIdEncryptionService? idEncryption,
        out Guid entityId
    )
    {
        entityId = Guid.Empty;
        var raw = GetValue(values, "Id");
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        if (
            idEncryption is not null
            && idEncryption.TryDecrypt(raw) is { } decrypted
            && decrypted != Guid.Empty
        )
        {
            entityId = decrypted;
            return true;
        }

        if (Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty)
        {
            entityId = parsed;
            return true;
        }

        return false;
    }

    public static string? NormalizeEmail(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
            return null;

        var normalized = SpreadsheetValueNormalizer.NormalizeEmailAddress(raw);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToLowerInvariant();
    }

    public static bool IsValidEmailAddress(string? raw, int maxLength = 256)
    {
        var normalized = NormalizeEmail(raw);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            return false;

        return System.Net.Mail.MailAddress.TryCreate(normalized, out var parsed)
            && string.Equals(parsed.Address, normalized, StringComparison.OrdinalIgnoreCase);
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

        if (digitsNormalized.Count(char.IsDigit) < 6)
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

    public static HashSet<string>? NormalizeSelectedColumns(IReadOnlyList<string>? selected)
    {
        if (selected is not { Count: > 0 })
            return null;

        var set = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
        if (set.Any(c => c.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)))
            set.Add("Id");
        return set;
    }
}

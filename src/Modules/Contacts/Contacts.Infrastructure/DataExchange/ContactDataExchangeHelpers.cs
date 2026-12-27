using System.Globalization;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.DataExchange;

/// <summary>
/// Shared helper primitives for Contacts <see cref="IEntityDataExchangeProvider"/> implementations.
/// </summary>
internal static class ContactDataExchangeHelpers
{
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

    public static bool TryParseUtcDateTime(
        string? raw,
        string? timeZoneId,
        out DateTime utcValue
    ) =>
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
            if (
                string.Equals(
                    SpreadsheetValueNormalizer.NormalizeTokenKey(candidate.ToString()),
                    normalizedKey,
                    StringComparison.Ordinal
                )
            )
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    public static bool IsValidEmailAddress(string? raw, int maxLength = 300)
    {
        var normalized = NormalizeContactValue(ContactPointType.Email, raw);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            return false;

        return System.Net.Mail.MailAddress.TryCreate(normalized, out var parsed)
            && string.Equals(parsed.Address, normalized, StringComparison.OrdinalIgnoreCase);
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

        var normalized = NormalizeContactValue(ContactPointType.Phone, raw);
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

    public static bool TryValidateContactValue(
        ContactPointType type,
        string? raw,
        int maxLength,
        out string errorCode,
        out string errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(raw) || SpreadsheetValueNormalizer.IsNullPlaceholder(raw))
        {
            errorCode = "REQUIRED_FIELD";
            errorMessage = "Contact point Value is required.";
            return false;
        }

        if (type == ContactPointType.Email)
        {
            var normalizedEmail = NormalizeContactValue(ContactPointType.Email, raw);
            if (
                string.IsNullOrWhiteSpace(normalizedEmail)
                || !System.Net.Mail.MailAddress.TryCreate(normalizedEmail, out var parsed)
                || !string.Equals(
                    parsed.Address,
                    normalizedEmail,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                errorCode = "INVALID_EMAIL";
                errorMessage = $"Email '{raw}' is invalid.";
                return false;
            }

            if (normalizedEmail.Length > maxLength)
            {
                errorCode = "MAX_LENGTH_EXCEEDED";
                errorMessage = $"Email '{normalizedEmail}' exceeds maximum length of {maxLength}.";
                return false;
            }

            errorCode = string.Empty;
            errorMessage = string.Empty;
            return true;
        }

        if (type is ContactPointType.Phone or ContactPointType.Fax)
            return TryValidatePhoneNumber(raw, maxLength, out errorCode, out errorMessage);

        var trimmed = NormalizeContactValue(type, raw);
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            errorCode = "REQUIRED_FIELD";
            errorMessage = "Contact point Value is required.";
            return false;
        }

        if (trimmed.Length > maxLength)
        {
            errorCode = "MAX_LENGTH_EXCEEDED";
            errorMessage = $"Contact point value exceeds maximum length of {maxLength}.";
            return false;
        }

        errorCode = string.Empty;
        errorMessage = string.Empty;
        return true;
    }

    public static string? NormalizeContactValue(ContactPointType type, string? rawValue)
    {
        if (
            string.IsNullOrWhiteSpace(rawValue)
            || SpreadsheetValueNormalizer.IsNullPlaceholder(rawValue)
        )
            return null;

        return type switch
        {
            ContactPointType.Email => SpreadsheetValueNormalizer
                .NormalizeEmailAddress(rawValue)
                ?.ToLowerInvariant()
                is { Length: > 0 } e
                ? e
                : null,
            ContactPointType.Phone or ContactPointType.Fax =>
                SpreadsheetValueNormalizer.NormalizePhoneNumber(rawValue) is { Length: > 0 } p
                    ? p
                    : null,
            _ => rawValue.Trim(),
        };
    }

    public static string FormatUtcTimestamp(DateTime value)
    {
        var utc =
            value.Kind == DateTimeKind.Utc ? value
            : value.Kind == DateTimeKind.Local ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public static string? FormatUtcTimestamp(DateTime? value) =>
        value.HasValue ? FormatUtcTimestamp(value.Value) : null;

    /// <summary>
    /// Creates, promotes, or updates the primary <see cref="ContactPoint"/> for a contact without duplicating rows,
    /// checking both uncommitted EF Core <c>Local</c> entries (for multi-row in-chunk upserts) and persisted records.
    /// </summary>
    public static async Task UpsertPrimaryContactPointAsync(
        ContactsDbContext db,
        Guid tenantId,
        Guid contactId,
        ContactPointType type,
        string? rawValue,
        Guid actorUserId,
        bool isNewContact,
        CancellationToken ct
    )
    {
        var normalized = NormalizeContactValue(type, rawValue);
        if (normalized is null)
            return;

        var localContacts = db
            .ContactPoints.Local.Where(c =>
                !c.IsDeleted && c.TenantId == tenantId && c.ContactId == contactId && c.Type == type
            )
            .ToList();

        List<ContactPoint> candidates;
        if (isNewContact)
        {
            candidates = localContacts;
        }
        else
        {
            var dbContacts = await db
                .ContactPoints.Where(c =>
                    !c.IsDeleted
                    && c.TenantId == tenantId
                    && c.ContactId == contactId
                    && c.Type == type
                )
                .ToListAsync(ct);

            candidates = [.. dbContacts];
            foreach (var local in localContacts)
            {
                if (candidates.All(c => c.Id != local.Id))
                    candidates.Add(local);
            }
        }

        var utcNow = DateTime.UtcNow;
        var comparer =
            type == ContactPointType.Email
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

        var matchingValue = candidates.FirstOrDefault(c =>
            string.Equals(NormalizeContactValue(type, c.Value) ?? c.Value, normalized, comparer)
        );
        if (matchingValue is not null)
        {
            foreach (
                var otherPrimary in candidates.Where(c => c.IsPrimary && c.Id != matchingValue.Id)
            )
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = actorUserId;
            }

            if (
                !matchingValue.IsPrimary
                || !string.Equals(matchingValue.Value, normalized, StringComparison.Ordinal)
            )
            {
                matchingValue.Value = normalized;
                matchingValue.IsPrimary = true;
                matchingValue.ModifiedAt = utcNow;
                matchingValue.ModifiedBy = actorUserId;
            }

            return;
        }

        var existingPrimary = candidates.FirstOrDefault(c => c.IsPrimary);
        if (existingPrimary is not null)
        {
            existingPrimary.Value = normalized;
            existingPrimary.ModifiedAt = utcNow;
            existingPrimary.ModifiedBy = actorUserId;
            return;
        }

        await db.ContactPoints.AddAsync(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = contactId,
                Type = type,
                Value = normalized,
                IsPrimary = true,
                CreatedAt = utcNow,
                CreatedBy = actorUserId,
            },
            ct
        );
    }

    public static List<string> BuildCaseVariants(IReadOnlyCollection<string> inputs)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var textInfo = CultureInfo.InvariantCulture.TextInfo;
        foreach (var raw in inputs)
        {
            var s = raw.Trim();
            if (s.Length == 0)
                continue;
            set.Add(s);
            var lower = s.ToLowerInvariant();
            set.Add(lower);
            set.Add(s.ToUpperInvariant());
            set.Add(textInfo.ToTitleCase(lower));
        }

        return set.ToList();
    }

    public static async Task<HashSet<Guid>> FindCandidateContactIdsBySearchTermsAsync(
        ContactsDbContext db,
        Guid tenantId,
        ContactType? contactType,
        IReadOnlyCollection<string> names,
        CancellationToken ct
    )
    {
        var candidateIds = new HashSet<Guid>();
        if (names.Count == 0)
            return candidateIds;

        var searchTerms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            foreach (
                var (
                    _,
                    tokenTerms
                ) in ContactLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(name)
            )
            {
                if (tokenTerms.Count == 0)
                    continue;
                foreach (var term in tokenTerms[0])
                    searchTerms.Add(term);
            }
        }

        if (searchTerms.Count == 0)
            return candidateIds;

        foreach (var chunk in searchTerms.Chunk(200))
        {
            var query = db
                .ContactLookupSearchTerms.AsNoTracking()
                .Where(t => t.TenantId == tenantId && chunk.Contains(t.Term));
            if (contactType.HasValue)
                query = query.Where(t => t.ContactType == contactType.Value);

            foreach (var pid in await query.Select(t => t.ContactId).Distinct().ToListAsync(ct))
                candidateIds.Add(pid);
        }

        return candidateIds;
    }

    public static async Task<
        Dictionary<Guid, List<ContactPoint>>
    > PreloadExistingContactPointsAsync(
        ContactsDbContext db,
        Guid tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken ct
    )
    {
        var result = new Dictionary<Guid, List<ContactPoint>>();
        if (contactIds.Count == 0)
            return result;

        foreach (var chunk in contactIds.Where(id => id != Guid.Empty).Distinct().Chunk(200))
        {
            var contacts = await db
                .ContactPoints.Where(c =>
                    !c.IsDeleted
                    && c.TenantId == tenantId
                    && chunk.Contains(c.ContactId)
                    && (c.Type == ContactPointType.Email || c.Type == ContactPointType.Phone)
                )
                .ToListAsync(ct);

            foreach (var c in contacts)
            {
                if (!result.TryGetValue(c.ContactId, out var list))
                {
                    list = [];
                    result[c.ContactId] = list;
                }
                list.Add(c);
            }
        }

        return result;
    }

    public static void UpsertPrimaryContactPointWithCache(
        ContactsDbContext db,
        Dictionary<Guid, List<ContactPoint>> cache,
        Guid tenantId,
        Guid contactId,
        ContactPointType type,
        string? rawValue,
        Guid actorUserId
    )
    {
        var normalized = NormalizeContactValue(type, rawValue);
        if (normalized is null)
            return;

        if (!cache.TryGetValue(contactId, out var contactContacts))
        {
            contactContacts = [];
            cache[contactId] = contactContacts;
        }

        var utcNow = DateTime.UtcNow;
        var comparer =
            type == ContactPointType.Email
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        var ofType = contactContacts.Where(c => c.Type == type && !c.IsDeleted).ToList();

        var matchingValue = ofType.FirstOrDefault(c =>
            string.Equals(NormalizeContactValue(type, c.Value) ?? c.Value, normalized, comparer)
        );
        if (matchingValue is not null)
        {
            foreach (var otherPrimary in ofType.Where(c => c.IsPrimary && c.Id != matchingValue.Id))
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = actorUserId;
            }

            if (
                !matchingValue.IsPrimary
                || !string.Equals(matchingValue.Value, normalized, StringComparison.Ordinal)
            )
            {
                matchingValue.Value = normalized;
                matchingValue.IsPrimary = true;
                matchingValue.ModifiedAt = utcNow;
                matchingValue.ModifiedBy = actorUserId;
            }

            return;
        }

        var existingPrimary = ofType.FirstOrDefault(c => c.IsPrimary);
        if (existingPrimary is not null)
        {
            existingPrimary.Value = normalized;
            existingPrimary.ModifiedAt = utcNow;
            existingPrimary.ModifiedBy = actorUserId;
            return;
        }

        var created = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            Type = type,
            Value = normalized,
            IsPrimary = true,
            CreatedAt = utcNow,
            CreatedBy = actorUserId,
        };
        db.ContactPoints.Add(created);
        contactContacts.Add(created);
    }

    public static async Task SyncContactTenantUsageIfInitializedAsync(
        ContactsDbContext db,
        Guid tenantId,
        int createdCount,
        CancellationToken ct
    )
    {
        if (createdCount <= 0)
            return;

        var usage = await db.ContactTenantUsages.FirstOrDefaultAsync(
            x => x.TenantId == tenantId,
            ct
        );
        if (usage is null)
            return;

        for (var i = 0; i < createdCount; i++)
            usage.TryReserve(-1);
    }
}

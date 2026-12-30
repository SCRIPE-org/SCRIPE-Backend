using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static partial class FinanceHandlerSupport
{
    public static bool FitsFinanceDecimalStorage(decimal value) =>
        value > -100_000_000_000_000m
        && value < 100_000_000_000_000m
        && value == decimal.Round(value, 4);

    public static bool PaymentIntentMatches(
        RecordedPayment payment,
        Guid payerContactId,
        Guid? reservationId,
        Guid? schedulableResourceId,
        Guid? facilityResourceProfileId,
        PaymentMethod method,
        string currencyCode,
        decimal amount,
        string? externalReference,
        string? reason,
        ResolvedScopeMetadata scope
    ) =>
        payment.PayerContactId == payerContactId
        && payment.ReservationId == reservationId
        && payment.SchedulableResourceId == schedulableResourceId
        && payment.FacilityResourceProfileId == facilityResourceProfileId
        && payment.BranchId == scope.BranchId
        && payment.SiteId == scope.SiteId
        && payment.DepartmentId == scope.DepartmentId
        && string.Equals(
            payment.SourceEntityTypeKey,
            scope.SourceEntityTypeKey,
            StringComparison.Ordinal
        )
        && payment.SourceEntityId == scope.SourceEntityId
        && payment.Method == method
        && string.Equals(payment.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase)
        && payment.Amount == amount
        && string.Equals(payment.ExternalReference, externalReference, StringComparison.Ordinal)
        && string.Equals(payment.Reason, reason, StringComparison.Ordinal);

    public static Result<Guid> RequireTenantAndPermission(
        ICurrentUser currentUser,
        string permission,
        ILocalizer l
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, l["finance.tenantRequired"]);
        if (!currentUser.HasPermission(permission))
            return Error.Forbidden(ErrorCodes.Forbidden, l["finance.permissionDenied"]);

        return tenantId.Value;
    }

    public static async Task<Result<Guid>> ResolveContactAsync(
        Guid tenantId,
        string encryptedId,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var id = ResolveRequiredId(encryptedId, ids, l);
        if (!id.IsSuccess)
            return id.Error;

        var contact = await contacts.GetByIdAsync(tenantId, id.Value, ct);
        return contact.IsSuccess
            ? contact.Value.ContactId
            : Error.NotFound(ErrorCodes.NotFound, l["finance.contactNotFound"]);
    }

    public static Result<Guid> ResolveRequiredId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var id = ids.TryDecrypt(encryptedId ?? string.Empty);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    public static Result<Guid?> ResolveOptionalId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
            return (Guid?)null;

        var id = ids.TryDecrypt(encryptedId);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    public static Result<string> NormalizeCurrency(string currencyCode, ILocalizer l)
    {
        var normalized = currencyCode?.Trim().ToUpperInvariant();
        return normalized is { Length: 3 } && normalized.All(char.IsLetter)
            ? normalized
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.currencyInvalid"]);
    }

    public static Result<string> NormalizeIdempotencyKey(string idempotencyKey, ILocalizer l)
    {
        var normalized = idempotencyKey?.Trim();
        return !string.IsNullOrWhiteSpace(normalized) && normalized.Length <= 120
            ? normalized
            : Error.Validation(ErrorCodes.Required, l["finance.idempotencyKeyInvalid"]);
    }

    public static Result<IReadOnlyList<DecodedLineAttribution>> DecodeLineAttributions(
        IReadOnlyList<PaymentLineAttributionInput> inputs,
        decimal expectedTotalAmount,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var decoded = new List<DecodedLineAttribution>(inputs.Count);
        var seenIds = new HashSet<Guid>();
        foreach (var item in inputs)
        {
            if (item.Amount <= 0m || !FitsFinanceDecimalStorage(item.Amount))
                return Error.Validation(ErrorCodes.Range, l["finance.lineAttributionInvalid"]);

            var lineId = ResolveRequiredId(item.InvoiceLineId, ids, l);
            if (!lineId.IsSuccess)
                return lineId.Error;

            if (!seenIds.Add(lineId.Value))
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l["finance.lineAttributionInvalid"]
                );

            decoded.Add(new DecodedLineAttribution(lineId.Value, item.Amount));
        }

        if (decoded.Sum(x => x.Amount) != expectedTotalAmount)
            return Error.Validation(ErrorCodes.Range, l["finance.lineAttributionInvalid"]);

        return decoded;
    }

    public static Task<string> GenerateInvoiceNumberAsync(
        ICustomerInvoiceRepository invoices,
        CancellationToken ct
    ) => GenerateNumberAsync("INV", invoices.InvoiceNumberExistsAsync, ct);

    public static Task<string> GeneratePaymentNumberAsync(
        IRecordedPaymentRepository payments,
        CancellationToken ct
    ) => GenerateNumberAsync("PAY", payments.PaymentNumberExistsAsync, ct);

    public static Task<string> GenerateReceiptNumberAsync(
        IPaymentReceiptRepository receipts,
        CancellationToken ct
    ) => GenerateNumberAsync("RCT", receipts.ReceiptNumberExistsAsync, ct);

    public static bool Exceeds(string? value, int maximum) =>
        value is not null && value.Trim().Length > maximum;

    public static string? NormalizeOptional(string? value, int maximum)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized)
            ? null
            : normalized[..Math.Min(normalized.Length, maximum)];
    }

    private static async Task<string> GenerateNumberAsync(
        string prefix,
        Func<string, CancellationToken, Task<bool>> exists,
        CancellationToken ct
    )
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomSuffix(6)}";
            if (!await exists(candidate, ct))
                return candidate;
        }

        return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> buffer = stackalloc char[length];
        for (var index = 0; index < length; index++)
            buffer[index] = alphabet[Random.Shared.Next(alphabet.Length)];

        return new string(buffer);
    }
}

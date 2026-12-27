using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Commands;

public sealed partial class CalculatePriceQuoteCommandHandler
{
    private bool TryParseQuoteInputs(
        CalculatePriceQuoteCommand request,
        out ParsedQuoteInputs parsed,
        out Error? error
    )
    {
        parsed = default!;
        error = null;

        var offeringId = Decrypt(request.OfferingId);
        var contactId = Decrypt(request.ContactId);
        var resourceId = DecryptOptional(request.SchedulableResourceId, out var invalidResource);
        var branchId = DecryptOptional(request.BranchId, out var invalidBranch);
        var siteId = DecryptOptional(request.SiteId, out var invalidSite);
        var departmentId = DecryptOptional(request.DepartmentId, out var invalidDept);
        var sourceEntityId = DecryptOptional(request.SourceEntityId, out var invalidSourceId);
        var currency = request.CurrencyCode?.Trim().ToUpperInvariant();

        if (
            !offeringId.HasValue
            || offeringId.Value == Guid.Empty
            || !contactId.HasValue
            || contactId.Value == Guid.Empty
            || invalidResource
            || invalidBranch
            || invalidSite
            || invalidDept
            || invalidSourceId
            || request.Quantity < 1
            || request.RequestedStartUtc.Kind != DateTimeKind.Utc
            || request.RequestedEndUtc.Kind != DateTimeKind.Utc
            || request.RequestedEndUtc <= request.RequestedStartUtc
            || request.ExpiresAtUtc.Kind != DateTimeKind.Utc
            || request.ExpiresAtUtc <= _clock.UtcNow
        )
        {
            error = Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);
            return false;
        }

        if (currency is null || currency.Length != 3 || !currency.All(char.IsLetter))
        {
            error = Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.currencyInvalid"]);
            return false;
        }

        string? normalizedSourceType = null;
        var hasTypeKey = request.SourceEntityTypeKey is not null;
        var hasSourceId = sourceEntityId.HasValue;
        if (hasTypeKey != hasSourceId)
        {
            error = Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);
            return false;
        }

        if (hasTypeKey)
        {
            normalizedSourceType = request.SourceEntityTypeKey!.Trim();
            if (
                string.IsNullOrWhiteSpace(normalizedSourceType)
                || normalizedSourceType.Length > 128
            )
            {
                error = Error.Validation(ErrorCodes.InvalidFormat, _l["pricing.quoteInputInvalid"]);
                return false;
            }

            if (_entityTypes is null || !_entityTypes.IsRegistered(normalizedSourceType))
            {
                error = Error.Validation(
                    ErrorCodes.UnknownEntityType,
                    _l["pricing.unknownSourceEntityType"]
                );
                return false;
            }
        }

        parsed = new ParsedQuoteInputs(
            offeringId.Value,
            resourceId,
            contactId.Value,
            currency,
            branchId,
            siteId,
            departmentId,
            normalizedSourceType,
            sourceEntityId
        );
        return true;
    }
}

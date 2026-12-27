using Core.Application.Abstractions.Crm;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Fail-closed fallback implementation of <see cref="ICatalogQuoteLookupReader"/> when CatalogPricing is not registered.
/// </summary>
public sealed class FallbackCatalogQuoteLookupReader : ICatalogQuoteLookupReader
{
    public Task<bool> HasActiveQuoteAsync(
        Guid tenantId,
        Guid? canonicalContactId,
        Guid? sourceEntityId,
        DateTime asOfUtc,
        CancellationToken ct = default
    ) => Task.FromResult(false);
}

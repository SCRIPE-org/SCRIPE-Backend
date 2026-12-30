namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module read contract for verifying whether an active, non-expired CPQ quote exists
/// for a customer contact or source CRM opportunity/lead (D5/C workflow gate <c>validate.active_quote</c>).
/// </summary>
public interface ICatalogQuoteLookupReader
{
    /// <summary>
    /// Returns <see langword="true"/> when at least one active, non-expired quote in <paramref name="tenantId"/>
    /// matches either <paramref name="sourceEntityId"/> or <paramref name="canonicalContactId"/> as of <paramref name="asOfUtc"/>.
    /// </summary>
    Task<bool> HasActiveQuoteAsync(
        Guid tenantId,
        Guid? canonicalContactId,
        Guid? sourceEntityId,
        DateTime asOfUtc,
        CancellationToken ct = default
    );
}

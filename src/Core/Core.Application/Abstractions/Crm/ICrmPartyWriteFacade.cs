namespace Core.Application.Abstractions.Crm;

public sealed record BatchPartyEnsureRequestItem(
    int RowNumber,
    string Kind, // "Person" | "Organization"
    string LegalNameEn,
    string? LegalNameAr,
    string? PrimaryEmail,
    string? PrimaryPhone,
    string? ExternalKey,
    string ReceiptCorrelationKey
);

public sealed record BatchPartyEnsureResultItem(
    int RowNumber,
    Guid PartyId,
    bool WasCreated
);

/// <summary>
/// Cross-module facade for transactional entity synchronization into PartyKernel.
/// </summary>
public interface ICrmPartyWriteFacade
{
    Task<Guid> EnsurePersonPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    );
    Task<Guid> EnsureOrganizationPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    );
    Task EnsureContactPointAsync(
        Guid partyId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    );
    Task EnsureRelationshipAsync(
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Batch-resolves or creates up to 250 Person/Organization parties + ContactPoints in a single
    /// SaveChangesAsync commit per chunk, matching normalized Email, Phone, or LegalName and recording
    /// deterministic UUIDv5 receipt IDs.
    /// </summary>
    Task<IReadOnlyDictionary<int, BatchPartyEnsureResultItem>> EnsurePartiesBatchAsync(
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    );
}

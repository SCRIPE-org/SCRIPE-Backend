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
    bool WasCreated,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

public sealed record BatchPartyContactPointRequestItem(
    Guid PartyId,
    string Kind,
    string Value,
    bool IsPrimary = true
);

public sealed record BatchPartyUpdateRequestItem(
    Guid PartyId,
    string Kind, // "Person" | "Organization"
    string? LegalNameEn,
    string? LegalNameAr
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

    /// <summary>
    /// Batch-upserts primary/secondary contact points for multiple parties in one unit-of-work save.
    /// </summary>
    async Task EnsureContactPointsBatchAsync(
        IReadOnlyList<BatchPartyContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var item in items)
        {
            await EnsureContactPointAsync(
                item.PartyId,
                item.Kind,
                item.Value,
                item.IsPrimary,
                cancellationToken
            );
        }
    }

    /// <summary>
    /// Batch-updates legal/display names on existing Person or Organization parties.
    /// </summary>
    async Task UpdatePartiesBatchAsync(
        IReadOnlyList<BatchPartyUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        // Default no-op for legacy stubs that only support Ensure*.
        await Task.CompletedTask;
    }
}

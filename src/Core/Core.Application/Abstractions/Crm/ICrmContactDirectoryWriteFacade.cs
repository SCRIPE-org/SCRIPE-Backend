namespace Core.Application.Abstractions.Crm;

public sealed record BatchContactEnsureRequestItem(
    int RowNumber,
    string Kind, // "Person" | "Organization"
    string LegalNameEn,
    string? LegalNameAr,
    string? PrimaryEmail,
    string? PrimaryPhone,
    string? ExternalKey,
    string ReceiptCorrelationKey
);

public sealed record BatchContactEnsureResultItem(
    int RowNumber,
    Guid ContactId,
    bool WasCreated,
    string? ErrorCode = null,
    string? ErrorMessage = null
);

public sealed record BatchContactPointRequestItem(
    Guid ContactId,
    string Kind,
    string Value,
    bool IsPrimary = true
);

public sealed record BatchContactUpdateRequestItem(
    Guid ContactId,
    string Kind, // "Person" | "Organization"
    string? LegalNameEn,
    string? LegalNameAr
);

/// <summary>
/// Cross-module facade for transactional entity synchronization into PartyKernel.
/// </summary>
public interface ICrmContactDirectoryWriteFacade
{
    Task<Guid> EnsurePersonContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    );
    Task<Guid> EnsureOrganizationContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    );
    Task EnsureContactPointAsync(
        Guid contactId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    );
    Task EnsureRelationshipAsync(
        Guid sourceContactId,
        Guid targetContactId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Batch-resolves or creates up to 250 Person/Organization parties + ContactPoints in a single
    /// SaveChangesAsync commit per chunk, matching normalized Email, Phone, or LegalName and recording
    /// deterministic UUIDv5 receipt IDs.
    /// </summary>
    Task<IReadOnlyDictionary<int, BatchContactEnsureResultItem>> EnsureContactsBatchAsync(
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Batch-upserts primary/secondary contact points for multiple parties in one unit-of-work save.
    /// </summary>
    async Task EnsureContactPointsBatchAsync(
        IReadOnlyList<BatchContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var item in items)
        {
            await EnsureContactPointAsync(
                item.ContactId,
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
    async Task UpdateContactsBatchAsync(
        IReadOnlyList<BatchContactUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        // Default no-op for legacy stubs that only support Ensure*.
        await Task.CompletedTask;
    }
}

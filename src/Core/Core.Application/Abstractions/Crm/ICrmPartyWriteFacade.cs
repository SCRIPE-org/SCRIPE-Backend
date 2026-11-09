namespace Core.Application.Abstractions.Crm;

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
}

using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Cross-module read service providing tenant-isolated projections of Contacts entities.
/// Delegates search, natural-key resolution, and batch hydration to focused helper engines.
/// </summary>
public sealed class CrmContactDirectoryReadService : ICrmContactDirectoryReadService
{
    private readonly ContactsDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public CrmContactDirectoryReadService(ContactsDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public Task<CrmContactMaskedSummaryDto?> GetContactSummaryAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    ) =>
        ContactSummaryBatchHydrator.GetContactSummaryAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            contactId,
            cancellationToken
        );

    public async Task<IReadOnlyList<CrmContactPointDto>> GetContactPointsAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var contactPoints = await _dbContext
            .ContactPoints.AsNoTracking()
            .Where(cp => cp.ContactId == contactId && cp.TenantId == tenantId && !cp.IsDeleted)
            .ToListAsync(cancellationToken);

        return contactPoints
            .Select(cp => new CrmContactPointDto(
                cp.Id,
                cp.ContactId,
                cp.Type.ToString(),
                cp.Value,
                cp.IsPrimary,
                true
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<CrmContactDatedRelationshipDto>> GetContactRelationshipsAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var relationships = await _dbContext
            .ContactRelationships.AsNoTracking()
            .Where(r =>
                (r.SourceContactId == contactId || r.TargetContactId == contactId)
                && r.TenantId == tenantId
                && !r.IsDeleted
            )
            .ToListAsync(cancellationToken);

        return relationships
            .Select(r => new CrmContactDatedRelationshipDto(
                r.Id,
                r.SourceContactId,
                r.TargetContactId,
                r.RelationshipType.ToString(),
                r.ValidFrom,
                r.ValidTo
            ))
            .ToList();
    }

    public Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        string searchTerm,
        CrmContactDirectoryReadPurpose purpose,
        CancellationToken cancellationToken = default
    ) => FindCandidateContactsAsync(searchTerm, purpose, null, true, true, cancellationToken);

    public async Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        string searchTerm,
        CrmContactDirectoryReadPurpose purpose,
        string? contactKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Array.Empty<CrmContactMaskedSummaryDto>();

        return await ContactCandidateSearchEngine.FindCandidateContactsAsync(
            _dbContext,
            tenantId.Value,
            searchTerm,
            contactKind,
            includeEmail,
            includePhone,
            cancellationToken
        );
    }

    public Task<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>> GetContactSummariesAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    ) => GetContactSummariesBatchAsync(contactIds, cancellationToken);

    public Task<
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>
    > GetContactSummariesBatchAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    ) =>
        ContactSummaryBatchHydrator.GetContactSummariesBatchAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            contactIds,
            cancellationToken
        );

    public Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>>
    > GetContactPointsBatchAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    ) =>
        ContactSummaryBatchHydrator.GetContactPointsBatchAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            contactIds,
            cancellationToken
        );

    public async Task<IReadOnlyList<Guid>> SearchContactIdsAsync(
        string searchTerm,
        string? contactKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Array.Empty<Guid>();

        return await ContactCandidateSearchEngine.SearchContactIdsAsync(
            _dbContext,
            tenantId.Value,
            searchTerm,
            contactKind,
            includeDisplayName,
            includeEmail,
            includePhone,
            maxResults,
            cancellationToken
        );
    }

    public async Task<CrmContactBatchMatchResult?> ResolveContactIdsBatchAsync(
        string contactKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CrmContactBatchMatchResult(
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            );
        }

        return await ContactNaturalKeyBatchResolver.ResolveContactIdsBatchAsync(
            _dbContext,
            tenantId.Value,
            contactKind,
            names,
            emails,
            cancellationToken
        );
    }
}

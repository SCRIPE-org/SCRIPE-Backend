using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Cross-module write facade providing idempotent entity synchronization into Contacts from authorized consumers.
/// Delegates deduplication, quota leases, batch provisioning, and contact-point upserts to focused helpers.
/// </summary>
public sealed class CrmContactDirectoryWriteFacade : ICrmContactDirectoryWriteFacade
{
    private readonly ContactsDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CrmContactDirectoryWriteFacade(
        ContactsDbContext dbContext,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
    }

    public Task<Guid> EnsurePersonContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    ) => EnsureSingleContactAsync(ContactType.Person, legalNameEn, cancellationToken);

    public Task<Guid> EnsureOrganizationContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    ) => EnsureSingleContactAsync(ContactType.Organization, legalNameEn, cancellationToken);

    public async Task EnsureContactPointAsync(
        Guid contactId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    )
    {
        if (
            contactId == Guid.Empty
            || !TryGetTenantId(out var tenantId)
            || string.IsNullOrWhiteSpace(value)
        )
            return;

        await ContactPointUpsertHelper.EnsureContactPointInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            contactId,
            kind,
            value,
            isPrimary,
            cancellationToken
        );
    }

    public async Task EnsureRelationshipAsync(
        Guid sourceContactId,
        Guid targetContactId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        if (
            sourceContactId == Guid.Empty
            || targetContactId == Guid.Empty
            || !TryGetTenantId(out var tenantId)
        )
            return;

        await ContactRelationshipUpsertHelper.EnsureRelationshipInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            sourceContactId,
            targetContactId,
            relationshipKind,
            cancellationToken
        );
    }

    public async Task<
        IReadOnlyDictionary<int, BatchContactEnsureResultItem>
    > EnsureContactsBatchAsync(
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return new Dictionary<int, BatchContactEnsureResultItem>();

        return await ContactBatchProvisioningEngine.EnsureContactsBatchInternalAsync(
            _dbContext,
            _currentUser,
            _featureChecker,
            _quotaCounterService,
            tenantId,
            items,
            cancellationToken
        );
    }

    public async Task EnsureContactPointsBatchAsync(
        IReadOnlyList<BatchContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return;

        await ContactPointUpsertHelper.EnsureContactPointsBatchInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            items,
            cancellationToken
        );
    }

    public async Task UpdateContactsBatchAsync(
        IReadOnlyList<BatchContactUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return;

        await ContactBatchUpdateHelper.UpdateContactsBatchInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            items,
            cancellationToken
        );
    }

    private async Task<Guid> EnsureSingleContactAsync(
        ContactType contactType,
        string legalNameEn,
        CancellationToken cancellationToken
    )
    {
        if (!TryGetTenantId(out var tenantId) || string.IsNullOrWhiteSpace(legalNameEn))
            return Guid.Empty;

        var cleanName = legalNameEn.Trim();
        var existingContactId = await ContactBatchDeduplicationMatcher.FindExistingContactByNameAsync(
            _dbContext,
            tenantId,
            contactType,
            cleanName,
            cancellationToken
        );
        if (existingContactId.HasValue)
            return existingContactId.Value;

        var isPerson = contactType == ContactType.Person;
        if (!ContactProvisioningPermissionPolicy.CanProvisionContact(_currentUser, isPerson))
            return Guid.Empty;

        var (usage, maxContacts) = await ContactBatchDeduplicationMatcher.PrepareContactUsageAsync(
            _dbContext,
            _featureChecker,
            tenantId,
            cancellationToken
        );
        if (usage is not null && !usage.TryReserve(maxContacts))
            return Guid.Empty;

        var reservedCounter = false;
        if (_quotaCounterService is not null)
        {
            reservedCounter = await _quotaCounterService.TryReserveSlotAsync(
                tenantId,
                QuotaResourceTypes.Contact,
                cancellationToken
            );
            if (!reservedCounter)
            {
                usage?.Release();
                return Guid.Empty;
            }
        }

        var utcNow = DateTime.UtcNow;
        var contactId = Guid.NewGuid();
        _dbContext.Contacts.Add(
            new Contact
            {
                Id = contactId,
                TenantId = tenantId,
                Type = contactType,
                DisplayName = cleanName,
                CreatedAt = utcNow,
                CreatedBy = _currentUser.Id,
            }
        );

        if (isPerson)
        {
            _dbContext.PersonProfiles.Add(
                new PersonProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = cleanName,
                    GivenName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = _currentUser.Id,
                }
            );
        }
        else
        {
            _dbContext.OrganizationProfiles.Add(
                new OrganizationProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    LegalName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = _currentUser.Id,
                }
            );
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            if (reservedCounter && _quotaCounterService is not null)
            {
                await _quotaCounterService.ConfirmReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Contact,
                    cancellationToken
                );
            }
        }
        catch
        {
            if (reservedCounter && _quotaCounterService is not null)
            {
                await _quotaCounterService.ReleaseReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Contact,
                    CancellationToken.None
                );
            }
            throw;
        }

        return contactId;
    }

    private bool TryGetTenantId(out Guid tenantId)
    {
        if (_currentUser.EffectiveTenantId is { } effective && effective != Guid.Empty)
        {
            tenantId = effective;
            return true;
        }

        tenantId = Guid.Empty;
        return false;
    }
}

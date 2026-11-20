using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Cross-module write facade providing idempotent entity synchronization into PartyKernel from authorized consumers.
/// Delegates deduplication, quota leases, batch provisioning, and contact-point upserts to focused helpers.
/// </summary>
public sealed class CrmPartyWriteFacade : ICrmPartyWriteFacade
{
    private readonly PartyKernelDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;

    public CrmPartyWriteFacade(
        PartyKernelDbContext dbContext,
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

    public Task<Guid> EnsurePersonPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    ) => EnsureSinglePartyAsync(PartyType.Person, legalNameEn, cancellationToken);

    public Task<Guid> EnsureOrganizationPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    ) => EnsureSinglePartyAsync(PartyType.Organization, legalNameEn, cancellationToken);

    public async Task EnsureContactPointAsync(
        Guid partyId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    )
    {
        if (
            partyId == Guid.Empty
            || !TryGetTenantId(out var tenantId)
            || string.IsNullOrWhiteSpace(value)
        )
            return;

        await PartyContactPointUpsertHelper.EnsureContactPointInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            partyId,
            kind,
            value,
            isPrimary,
            cancellationToken
        );
    }

    public async Task EnsureRelationshipAsync(
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        if (
            sourcePartyId == Guid.Empty
            || targetPartyId == Guid.Empty
            || !TryGetTenantId(out var tenantId)
        )
            return;

        await PartyRelationshipUpsertHelper.EnsureRelationshipInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            sourcePartyId,
            targetPartyId,
            relationshipKind,
            cancellationToken
        );
    }

    public async Task<IReadOnlyDictionary<int, BatchPartyEnsureResultItem>> EnsurePartiesBatchAsync(
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return new Dictionary<int, BatchPartyEnsureResultItem>();

        return await PartyBatchProvisioningEngine.EnsurePartiesBatchInternalAsync(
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
        IReadOnlyList<BatchPartyContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return;

        await PartyContactPointUpsertHelper.EnsureContactPointsBatchInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            items,
            cancellationToken
        );
    }

    public async Task UpdatePartiesBatchAsync(
        IReadOnlyList<BatchPartyUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return;

        await PartyBatchUpdateHelper.UpdatePartiesBatchInternalAsync(
            _dbContext,
            tenantId,
            _currentUser.Id,
            items,
            cancellationToken
        );
    }

    private async Task<Guid> EnsureSinglePartyAsync(
        PartyType partyType,
        string legalNameEn,
        CancellationToken cancellationToken
    )
    {
        if (!TryGetTenantId(out var tenantId) || string.IsNullOrWhiteSpace(legalNameEn))
            return Guid.Empty;

        var cleanName = legalNameEn.Trim();
        var existingPartyId = await PartyBatchDeduplicationMatcher.FindExistingPartyByNameAsync(
            _dbContext,
            tenantId,
            partyType,
            cleanName,
            cancellationToken
        );
        if (existingPartyId.HasValue)
            return existingPartyId.Value;

        var isPerson = partyType == PartyType.Person;
        if (!PartyProvisioningPermissionPolicy.CanProvisionParty(_currentUser, isPerson))
            return Guid.Empty;

        var (usage, maxParties) = await PartyBatchDeduplicationMatcher.PreparePartyUsageAsync(
            _dbContext,
            _featureChecker,
            tenantId,
            cancellationToken
        );
        if (usage is not null && !usage.TryReserve(maxParties))
            return Guid.Empty;

        var reservedCounter = false;
        if (_quotaCounterService is not null)
        {
            reservedCounter = await _quotaCounterService.TryReserveSlotAsync(
                tenantId,
                QuotaResourceTypes.Party,
                cancellationToken
            );
            if (!reservedCounter)
            {
                usage?.Release();
                return Guid.Empty;
            }
        }

        var utcNow = DateTime.UtcNow;
        var partyId = Guid.NewGuid();
        _dbContext.Parties.Add(
            new Party
            {
                Id = partyId,
                TenantId = tenantId,
                Type = partyType,
                DisplayName = cleanName,
                CreatedAt = utcNow,
                CreatedBy = _currentUser.Id,
            }
        );

        if (isPerson)
        {
            _dbContext.PartyPeople.Add(
                new PartyPerson
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
                    FullName = cleanName,
                    GivenName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = _currentUser.Id,
                }
            );
        }
        else
        {
            _dbContext.PartyOrganizations.Add(
                new PartyOrganization
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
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
                    QuotaResourceTypes.Party,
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
                    QuotaResourceTypes.Party,
                    CancellationToken.None
                );
            }
            throw;
        }

        return partyId;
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

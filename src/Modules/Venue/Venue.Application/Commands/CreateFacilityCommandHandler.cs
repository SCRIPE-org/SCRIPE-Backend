using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.Facility;

/// <summary>Handler for <see cref="CreateFacilityCommand"/>.</summary>
public sealed class CreateFacilityCommandHandler
    : IRequestHandler<CreateFacilityCommand, Result<string>>
{
    private readonly IFacilityRepository _repository;
    private readonly IVenueProfileRepository _venueProfileRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateFacilityCommandHandler"/>.
    /// </summary>
    public CreateFacilityCommandHandler(
        IFacilityRepository repository,
        IVenueProfileRepository venueProfileRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        FacilityOperationalScopeGuard scopeGuard
    )
    {
        _repository = repository;
        _venueProfileRepository = venueProfileRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scopeGuard = scopeGuard;
    }

    /// <summary>
    /// Creates a facility under a venue profile and returns its encrypted identifier.
    /// </summary>
    public async Task<Result<string>> Handle(CreateFacilityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var venueProfileId = _idEncryption.TryDecrypt(request.VenueProfileId);
        if (!venueProfileId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("venueProfile") }]
            );
        }

        // Same-module parent — a direct repository lookup, not a cross-module reader. The
        // global tenant query filter already means a foreign-tenant venue is invisible here,
        // so "not found" and "belongs to another tenant" collapse to the same NotFound.
        var venue = await _venueProfileRepository.GetByIdAsync(venueProfileId.Value, ct);
        if (venue == null || venue.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("venueProfile"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(venue, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        // The quota check-then-insert was a TOCTOU race: two concurrent requests could both
        // read a count under the limit before either committed, silently exceeding
        // Venue.MaxFacilities with no error to either caller. A per-tenant distributed lock
        // serializes the whole check-then-insert critical section, closing the race without
        // depending on a DB-level constraint (there is no single unique VALUE to constrain --
        // the rule is a row COUNT).
        IAsyncDisposable? quotaLock;
        try
        {
            quotaLock = await _distributedLock.AcquireAsync(
                $"facility-quota:{tenantId.Value}",
                expiry: TimeSpan.FromSeconds(10),
                waitTimeout: TimeSpan.FromSeconds(5),
                ct
            );
        }
        catch (TimeoutException)
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["facility.quotaCheckBusy"]);
        }

        await using (quotaLock)
        {
            var maxFacilities = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Venue.MaxFacilities",
                ct
            );
            if (maxFacilities >= 0)
            {
                var currentCount = await _repository.CountForTenantAsync(ct);
                if (currentCount >= maxFacilities)
                {
                    return Error.Validation(ErrorCodes.QuotaExceeded, _l["facility.quotaExceeded"]);
                }
            }

            if (await _repository.CodeExistsAsync(venueProfileId.Value, request.Code, null, ct))
            {
                return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("facility"));
            }

            var entity = new Entity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                VenueProfileId = venueProfileId.Value,
                Code = request.Code,
                Name = request.Name,
                Description = request.Description,
                IsActive = true,
            };

            await _repository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(entity.Id);
        }
    }
}

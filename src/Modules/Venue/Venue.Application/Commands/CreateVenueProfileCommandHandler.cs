using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

using Entity = Venue.Domain.Entities.VenueProfile;

/// <summary>Handler for <see cref="CreateVenueProfileCommand"/>.</summary>
public sealed class CreateVenueProfileCommandHandler
    : IRequestHandler<CreateVenueProfileCommand, Result<string>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ISiteReader _siteReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IDistributedLock _distributedLock;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateVenueProfileCommandHandler"/>.
    /// </summary>
    public CreateVenueProfileCommandHandler(
        IVenueProfileRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ISiteReader siteReader,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IDistributedLock distributedLock,
        FacilityOperationalScopeGuard scopeGuard
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _siteReader = siteReader;
        _l = localizer;
        _currentUser = currentUser;
        _distributedLock = distributedLock;
        _scopeGuard = scopeGuard;
    }

    /// <summary>
    /// Creates a venue profile linked to a site and returns its encrypted identifier.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateVenueProfileCommand request,
        CancellationToken ct
    )
    {
        // Trusted tenant context only — EffectiveTenantId honours a system admin's
        // X-Tenant-Context override; the raw TenantId claim does not. Fail closed
        // when no tenant context is present rather than defaulting or accepting one
        // from the request.
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var siteId = _idEncryption.TryDecrypt(request.SiteId);
        if (!siteId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("site") }]
            );
        }

        // Fail closed (D-25): a foreign or non-existent site returns the identical NotFound —
        // a caller can never distinguish "does not exist" from "belongs to another tenant".
        var siteResult = await _siteReader.GetByIdAsync(tenantId.Value, siteId.Value, ct);
        if (!siteResult.IsSuccess)
        {
            return siteResult.Error;
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessSiteAsync(
            tenantId.Value,
            siteId.Value,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        // True-concurrent duplicate Code/Name creation was an uncaught-500 path: two simultaneous
        // requests could both pass CodeExistsAsync/NameExistsAsync before either committed, then
        // race at the DB's unique index and throw an unhandled DbUpdateException (commands never
        // pass through DomainExceptionHandler). A per-tenant distributed lock serializes the
        // whole check-then-insert critical section, mirroring the identical fix in
        // CreateFacilityCommandHandler — one lock covers both the Code and Name uniqueness races
        // since both are scoped per-tenant.
        IAsyncDisposable? codeLock;
        try
        {
            codeLock = await _distributedLock.AcquireAsync(
                $"venue-profile-code:{tenantId.Value}",
                expiry: TimeSpan.FromSeconds(10),
                waitTimeout: TimeSpan.FromSeconds(5),
                ct
            );
        }
        catch (TimeoutException)
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["venueProfile.codeCheckBusy"]);
        }

        await using (codeLock)
        {
            if (await _repository.CodeExistsAsync(request.Code, null, ct))
            {
                return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("venueProfile"));
            }

            if (await _repository.NameExistsAsync(request.Name, null, ct))
            {
                return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("venueProfile"));
            }

            var entity = new Entity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                SiteId = siteId.Value,
                Code = request.Code,
                Name = request.Name,
                Description = request.Description,
                IsActive = true,
                EnableGuestExperience = request.EnableGuestExperience ?? false,
                ExposeCancellationToGuests = request.ExposeCancellationToGuests ?? false,
            };

            await _repository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(entity.Id);
        }
    }
}

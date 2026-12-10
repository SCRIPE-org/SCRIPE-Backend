using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for DeleteFacilityCommand
/// </summary>
public sealed class DeleteFacilityCommandHandler : IRequestHandler<DeleteFacilityCommand, Result>
{
    private readonly IFacilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;
    private readonly IDistributedLock _distributedLock;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteFacilityCommandHandler"/>.
    /// </summary>
    public DeleteFacilityCommandHandler(
        IFacilityRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard,
        IDistributedLock distributedLock
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _scopeGuard = scopeGuard;
        _distributedLock = distributedLock;
    }

    /// <summary>
    /// Soft-deletes the specified facility after enforcing scope, concurrency locks, and dependent resource checks.
    /// </summary>
    public async Task<Result> Handle(DeleteFacilityCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facility") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        IAsyncDisposable? quotaLock;
        IAsyncDisposable? profileLock = null;
        try
        {
            // Canonical lock ordering prevents TOCTOU races with concurrent court/profile creation.
            quotaLock = await _distributedLock.AcquireAsync(
                $"resource-quota:{entity.TenantId}",
                expiry: TimeSpan.FromSeconds(10),
                waitTimeout: TimeSpan.FromSeconds(5),
                ct
            );
            try
            {
                profileLock = await _distributedLock.AcquireAsync(
                    $"facility-resource-profile-code:{id}",
                    expiry: TimeSpan.FromSeconds(10),
                    waitTimeout: TimeSpan.FromSeconds(5),
                    ct
                );
            }
            catch
            {
                await quotaLock.DisposeAsync();
                throw;
            }
        }
        catch (TimeoutException)
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["facility.deleteBusy"]);
        }

        await using (quotaLock)
        await using (profileLock)
        {
            return await _unitOfWork.ExecuteInTransactionAsync<Result>(
                async txCt =>
                {
                    if (await _repository.HasActiveSchedulableResourcesAsync(id, txCt))
                    {
                        return Error.Conflict(
                            ErrorCodes.HasDependentChildren,
                            _l["facility.hasResourceProfiles"]
                        );
                    }

                    await _repository.ArchiveOrphanedResourceProfilesAsync(id, txCt);
                    _repository.Delete(entity);
                    await _unitOfWork.SaveChangesAsync(txCt);

                    return Result.Success();
                },
                ct
            );
        }
    }
}

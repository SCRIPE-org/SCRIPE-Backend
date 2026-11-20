using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>Handler for <see cref="UpdateFacilityCommand"/>.</summary>
public sealed class UpdateFacilityCommandHandler : IRequestHandler<UpdateFacilityCommand, Result>
{
    private readonly IFacilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateFacilityCommandHandler"/>.
    /// </summary>
    public UpdateFacilityCommandHandler(
        IFacilityRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _scopeGuard = scopeGuard;
    }

    /// <summary>
    /// Updates an existing facility after enforcing scope and concurrency checks.
    /// </summary>
    public async Task<Result> Handle(UpdateFacilityCommand request, CancellationToken ct)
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

        if (entity.RowVersion is not null && entity.RowVersion.Length > 0)
        {
            if (
                request.RowVersion is null
                || request.RowVersion.Length == 0
                || !entity.RowVersion.SequenceEqual(request.RowVersion)
            )
            {
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["venue.concurrencyConflict"]
                );
            }
            _unitOfWork.SetOriginalRowVersion(entity, request.RowVersion);
        }

        if (await _repository.CodeExistsAsync(entity.VenueProfileId, request.Code, id, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("facility"));
        }

        entity.Code = request.Code;
        entity.Name = request.Name;
        entity.Description = request.Description;

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["venue.concurrencyConflict"]);
        }

        return Result.Success();
    }
}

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
/// Handler for DeleteSchedulableResourceCommand
/// </summary>
public sealed class DeleteSchedulableResourceCommandHandler
    : IRequestHandler<DeleteSchedulableResourceCommand, Result>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteSchedulableResourceCommandHandler"/>.
    /// </summary>
    public DeleteSchedulableResourceCommandHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _scope = scope;
    }

    /// <summary>
    /// Soft-deletes the specified schedulable resource after enforcing scope and dependency checks.
    /// </summary>
    public async Task<Result> Handle(DeleteSchedulableResourceCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }
        var scopeResult = await _scope.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        if (await _repository.HasChildrenAsync(id, ct))
        {
            return Error.Conflict(
                ErrorCodes.HasDependentChildren,
                _l["schedulableResource.hasChildren"]
            );
        }

        if (await _repository.HasReservationsAsync(id, ct))
        {
            return Error.Conflict(
                ErrorCodes.HasDependentChildren,
                _l["schedulableResource.hasReservations"]
            );
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

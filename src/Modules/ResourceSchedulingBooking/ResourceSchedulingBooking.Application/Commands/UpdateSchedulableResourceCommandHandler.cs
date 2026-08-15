using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Validation;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>Handler for UpdateSchedulableResourceCommand.</summary>
public sealed class UpdateSchedulableResourceCommandHandler : IRequestHandler<UpdateSchedulableResourceCommand, Result>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateSchedulableResourceCommandHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateSchedulableResourceCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        if (await _repository.NameExistsAsync(request.Name, id, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("schedulableResource"));
        }

        Guid? parentId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentSchedulableResourceId))
        {
            parentId = _idEncryption.TryDecrypt(request.ParentSchedulableResourceId);
            if (!parentId.HasValue)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
            }

            var parent = await _repository.GetByIdAsync(parentId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
            }

            var ancestorIds = await _repository.GetAncestorIdsAsync(parentId.Value, ct);
            if (CompositionCycleGuard.WouldCreateCycle(id, parentId.Value, ancestorIds))
            {
                return Error.Validation(ErrorCodes.CompositionCycle, _l["schedulableResource.compositionCycle"]);
            }
        }

        CapacityPolicy? capacity = null;
        if (!request.IsComposite)
        {
            if (request.MaxConcurrentUsage < 1 || request.UnitCount < 1)
            {
                return Error.Validation(ErrorCodes.Range, _l["publicationChecklist.capacityPolicyInvalid"]);
            }

            capacity = new CapacityPolicy
            {
                AllocationMode = request.AllocationMode,
                MaxConcurrentUsage = request.MaxConcurrentUsage,
                OverbookingAllowed = false,
            };
        }

        entity.Name = request.Name;
        entity.Description = request.Description;
        entity.ParentSchedulableResourceId = parentId;
        entity.IsComposite = request.IsComposite;
        entity.NamedUnitLabel = request.NamedUnitLabel;
        entity.UnitCount = request.IsComposite ? 0 : request.UnitCount;
        entity.Capacity = capacity;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

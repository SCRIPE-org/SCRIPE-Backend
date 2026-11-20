using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Validation;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>Handler for <see cref="UpdateSchedulableResourceCommand"/>.</summary>
public sealed class UpdateSchedulableResourceCommandHandler
    : IRequestHandler<UpdateSchedulableResourceCommand, Result>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateSchedulableResourceCommandHandler"/>.
    /// </summary>
    public UpdateSchedulableResourceCommandHandler(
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
    /// Updates an existing schedulable resource after enforcing scope, hierarchy, and concurrency checks.
    /// </summary>
    public async Task<Result> Handle(UpdateSchedulableResourceCommand request, CancellationToken ct)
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

        if (request.RowVersion is not null && request.RowVersion.Length > 0)
        {
            if (
                entity.RowVersion is not null
                && entity.RowVersion.Length > 0
                && !entity.RowVersion.SequenceEqual(request.RowVersion)
            )
            {
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["venue.concurrencyConflict"]
                );
            }
            _unitOfWork.SetOriginalRowVersion(entity, request.RowVersion);
        }

        if (await _repository.NameExistsAsync(request.Name, id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("schedulableResource")
            );
        }

        Guid? parentId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentSchedulableResourceId))
        {
            parentId = _idEncryption.TryDecrypt(request.ParentSchedulableResourceId);
            if (!parentId.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
                );
            }

            var parent = await _repository.GetByIdAsync(parentId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
            }
            var parentScope = await _scope.EnsureCanAccessAsync(parent, ct);
            if (!parentScope.IsSuccess)
                return parentScope.Error;

            var ancestorIds = await _repository.GetAncestorIdsAsync(parentId.Value, ct);
            if (CompositionCycleGuard.WouldCreateCycle(id, parentId.Value, ancestorIds))
            {
                return Error.Validation(
                    ErrorCodes.CompositionCycle,
                    _l["schedulableResource.compositionCycle"]
                );
            }
        }

        CapacityPolicy? capacity = null;
        if (!request.IsComposite)
        {
            if (request.MaxConcurrentUsage < 1 || request.UnitCount < 1)
            {
                return Error.Validation(
                    ErrorCodes.Range,
                    _l["publicationChecklist.capacityPolicyInvalid"]
                );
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
        entity.ImageUrl = request.ImageUrl;
        entity.PhotoMetadata = request.PhotoMetadata;

        if (request.SlotPolicy is not null)
        {
            if (
                request.SlotPolicy.SlotDurationMinutes <= 0
                || request.SlotPolicy.StartIncrementMinutes <= 0
            )
            {
                return Error.Validation(ErrorCodes.Range, _l["booking.slotPolicyInvalid"]);
            }
            if (!string.IsNullOrWhiteSpace(request.SlotPolicy.TimeZoneId))
            {
                var tz = Core.Application.Scheduling.TimeZoneContext.Create(
                    request.SlotPolicy.TimeZoneId
                );
                if (!tz.IsSuccess)
                    return tz.Error;
            }
            entity.SlotPolicy = new BookingSlotPolicy
            {
                SlotDurationMinutes = request.SlotPolicy.SlotDurationMinutes,
                StartIncrementMinutes = request.SlotPolicy.StartIncrementMinutes,
                TimeZoneId = request.SlotPolicy.TimeZoneId,
                AllowMultiSlot = request.SlotPolicy.AllowMultiSlot,
            };
        }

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

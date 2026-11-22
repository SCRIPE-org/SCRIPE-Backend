using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Handler for PublishSchedulableResourceCommand. Re-evaluates the full publication checklist
/// (<see cref="PublicationChecklistEvaluator"/>) at the trusted write boundary rather than
/// trusting a client-supplied "I checked already" flag — the checklist can go stale between a
/// caller reading it and submitting Publish (e.g. another operator archives the linked profile
/// in between). Already-published is treated as an idempotent success, not an error.
/// </summary>
public sealed class PublishSchedulableResourceCommandHandler
    : IRequestHandler<PublishSchedulableResourceCommand, Result>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IAvailabilityCalendarRepository _calendars;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="PublishSchedulableResourceCommandHandler"/>.
    /// </summary>
    public PublishSchedulableResourceCommandHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        IFacilityResourceProfileReader profileReader,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAvailabilityCalendarRepository calendars,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _profileReader = profileReader;
        _currentUser = currentUser;
        _l = localizer;
        _calendars = calendars;
        _scope = scope;
    }

    /// <summary>
    /// Validates publication prerequisites and transitions the resource to Published status.
    /// </summary>
    public async Task<Result> Handle(
        PublishSchedulableResourceCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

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

        if (entity.PublicationStatus == PublicationStatus.Published)
        {
            return Result.Success();
        }

        var profileResult = await _profileReader.GetByIdAsync(
            tenantId.Value,
            entity.FacilityResourceProfileId,
            ct
        );
        var hasChildren = entity.IsComposite && await _repository.HasChildrenAsync(id, ct);
        var hasCalendar =
            entity.IsComposite
            || await _calendars.HasAnyUsableActiveCalendarAsync(id, DateTime.UtcNow, ct);

        var checklist = PublicationChecklistEvaluator.Evaluate(
            entity,
            profileResult.IsSuccess ? profileResult.Value : null,
            hasChildren,
            hasCalendar,
            _l
        );

        if (!checklist.CanPublish)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["schedulableResource.notReady"]
            );
        }

        entity.PublicationStatus = PublicationStatus.Published;
        entity.PublishedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

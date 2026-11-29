using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Handler for <see cref="GetSchedulableResourcePublicationChecklistQuery"/>.</summary>
public sealed class GetSchedulableResourcePublicationChecklistQueryHandler
    : IRequestHandler<
        GetSchedulableResourcePublicationChecklistQuery,
        Result<PublicationChecklistReport>
    >
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFacilityResourceProfileReader _profileReader;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IAvailabilityCalendarRepository _calendars;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSchedulableResourcePublicationChecklistQueryHandler"/>.
    /// </summary>
    public GetSchedulableResourcePublicationChecklistQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IFacilityResourceProfileReader profileReader,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAvailabilityCalendarRepository calendars,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _profileReader = profileReader;
        _currentUser = currentUser;
        _l = localizer;
        _calendars = calendars;
        _scope = scope;
    }

    /// <summary>
    /// Evaluates publication readiness prerequisites and returns blockers for a schedulable resource.
    /// </summary>
    public async Task<Result<PublicationChecklistReport>> Handle(
        GetSchedulableResourcePublicationChecklistQuery request,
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

        var profileResult = await _profileReader.GetByIdAsync(
            tenantId.Value,
            entity.FacilityResourceProfileId,
            ct
        );

        // Slice A simplification: "at least one child" (not filtered by archived state) —
        // see PublicationChecklistEvaluator's doc comment.
        var hasChildren = entity.IsComposite && await _repository.HasChildrenAsync(id, ct);
        var hasCalendar =
            entity.IsComposite
            || await _calendars.HasAnyUsableActiveCalendarAsync(id, DateTime.UtcNow, ct);

        return PublicationChecklistEvaluator.Evaluate(
            entity,
            profileResult.IsSuccess ? profileResult.Value : null,
            hasChildren,
            hasCalendar,
            _l
        );
    }
}

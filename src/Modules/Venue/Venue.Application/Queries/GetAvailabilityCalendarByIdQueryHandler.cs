using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handles retrieval of a single availability calendar by encrypted identifier.
/// </summary>
public sealed class GetAvailabilityCalendarByIdQueryHandler
    : IRequestHandler<GetAvailabilityCalendarByIdQuery, Result<AvailabilityCalendarResponse>>
{
    private readonly IAvailabilityCalendarRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetAvailabilityCalendarByIdQueryHandler"/> class.
    /// </summary>
    public GetAvailabilityCalendarByIdQueryHandler(
        IAvailabilityCalendarRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _secureIds = secureIds;
        _l = localizer;
        _resources = resources;
        _scope = scope;
    }

    /// <summary>
    /// Handles the <see cref="GetAvailabilityCalendarByIdQuery"/> request.
    /// </summary>
    public async Task<Result<AvailabilityCalendarResponse>> Handle(
        GetAvailabilityCalendarByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("availabilityCalendar") }]
            );
        }
        var id = decryptedId.Value;

        // Same-module lookup — the tenant global query filter already scopes this to the caller's
        // tenant, so a foreign-tenant calendar id returns the identical NotFound as a missing one.
        var entity = await _repository.GetByIdWithWindowsAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("availabilityCalendar"));
        }
        var resource = await _resources.GetByIdAsync(entity.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("availabilityCalendar"));

        return entity.ToResponse(_secureIds);
    }
}

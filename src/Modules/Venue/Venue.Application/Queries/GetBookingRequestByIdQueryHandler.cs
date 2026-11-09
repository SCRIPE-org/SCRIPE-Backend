using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Handler for GetBookingRequestByIdQuery.</summary>
/// <summary>
/// Represents the GetBookingRequestByIdQueryHandler type.
/// </summary>
public sealed class GetBookingRequestByIdQueryHandler
    : IRequestHandler<GetBookingRequestByIdQuery, Result<BookingRequestResponse>>
{
    private readonly IBookingRequestRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IReservationRepository _reservations;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    public GetBookingRequestByIdQueryHandler(
        IBookingRequestRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        IReservationRepository reservations,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _reservations = reservations;
        _resources = resources;
        _scope = scope;
    }

    public async Task<Result<BookingRequestResponse>> Handle(
        GetBookingRequestByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("bookingRequest") }]
            );
        }
        var id = decryptedId.Value;

        // Same-module lookup — the tenant global query filter already scopes this to the caller's
        // tenant, so a foreign-tenant bookingRequest id returns the identical NotFound as a missing one.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("bookingRequest"));
        }
        var reservation = await _reservations.GetByIdAsync(entity.ReservationId, ct);
        var resource = reservation is null
            ? null
            : await _resources.GetByIdAsync(reservation.ResourceId, ct);
        if (
            reservation is null
            || reservation.IsDeleted
            || resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("bookingRequest"));

        return _mapper.Map<BookingRequestResponse>(entity);
    }
}

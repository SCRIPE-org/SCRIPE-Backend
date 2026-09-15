using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.Authorization;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>Handler for GetBookingRequestsQuery.</summary>
public sealed class GetBookingRequestsQueryHandler
    : IRequestHandler<GetBookingRequestsQuery, Result<PagedResult<BookingRequestListResponse>>>
{
    private readonly IBookingRequestRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IReservationRepository _reservations;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    public GetBookingRequestsQueryHandler(
        IBookingRequestRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        IReservationRepository reservations,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _reservations = reservations;
        _resources = resources;
        _scope = scope;
    }

    public async Task<Result<PagedResult<BookingRequestListResponse>>> Handle(
        GetBookingRequestsQuery request,
        CancellationToken ct)
    {
        Guid? reservationId = null;
        if (!string.IsNullOrWhiteSpace(request.ReservationId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.ReservationId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("reservation") }]);
            }
            reservationId = decrypted.Value;
        }

        var (items, totalCount) = await _repository.GetPagedAsync(request.Page, request.PageSize, reservationId, ct);

        var authorized = new List<BookingRequest>(items.Count);
        foreach (var bookingRequest in items)
        {
            var reservation = await _reservations.GetByIdAsync(bookingRequest.ReservationId, ct);
            if (reservation is null || reservation.IsDeleted)
                continue;

            var resource = await _resources.GetByIdAsync(reservation.ResourceId, ct);
            if (resource is not null && !resource.IsDeleted
                && (await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess)
                authorized.Add(bookingRequest);
        }

        var dtos = _mapper.Map<List<BookingRequestListResponse>>(
            authorized.Count == items.Count ? items : authorized);
        return new PagedResult<BookingRequestListResponse>(
            dtos,
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}

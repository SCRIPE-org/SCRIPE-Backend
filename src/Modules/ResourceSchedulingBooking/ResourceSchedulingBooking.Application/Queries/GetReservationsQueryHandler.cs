using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Authorization;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>Handler for GetReservationsQuery.</summary>
public sealed class GetReservationsQueryHandler
    : IRequestHandler<GetReservationsQuery, Result<PagedResult<ReservationListResponse>>>
{
    private readonly IReservationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    public GetReservationsQueryHandler(
        IReservationRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _resources = resources;
        _scope = scope;
    }

    public async Task<Result<PagedResult<ReservationListResponse>>> Handle(
        GetReservationsQuery request,
        CancellationToken ct)
    {
        Guid? resourceId = null;
        if (!string.IsNullOrWhiteSpace(request.ResourceId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.ResourceId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
            }
            resourceId = decrypted.Value;
        }

        var (items, totalCount) = await _repository.GetPagedAsync(request.Page, request.PageSize, resourceId, ct);

        var authorized = new List<ResourceSchedulingBooking.Domain.Entities.Reservation>();
        foreach (var reservation in items)
        {
            var resource = await _resources.GetByIdAsync(reservation.ResourceId, ct);
            if (resource is not null && !resource.IsDeleted
                && (await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess)
                authorized.Add(reservation);
        }

        var dtos = _mapper.Map<List<ReservationListResponse>>(
            authorized.Count == items.Count ? items : authorized);
        return new PagedResult<ReservationListResponse>(
            dtos,
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}

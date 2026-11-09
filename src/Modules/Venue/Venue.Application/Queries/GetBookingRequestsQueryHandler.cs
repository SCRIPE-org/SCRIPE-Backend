using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Handler for GetBookingRequestsQuery.</summary>
/// <summary>
/// Represents the GetBookingRequestsQueryHandler type.
/// </summary>
public sealed class GetBookingRequestsQueryHandler
    : IRequestHandler<GetBookingRequestsQuery, Result<PagedResult<BookingRequestListResponse>>>
{
    private readonly IBookingRequestRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IReservationRepository _reservations;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IOperationalScopeAccessResolver _scopeGuard;
    private readonly ICurrentUser _currentUser;

    public GetBookingRequestsQueryHandler(
        IBookingRequestRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        IReservationRepository reservations,
        ISchedulableResourceRepository resources,
        IOperationalScopeAccessResolver scopeGuard,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _reservations = reservations;
        _resources = resources;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<BookingRequestListResponse>>> Handle(
        GetBookingRequestsQuery request,
        CancellationToken ct
    )
    {
        Guid? reservationId = null;
        if (!string.IsNullOrWhiteSpace(request.ReservationId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.ReservationId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
                );
            }
            reservationId = decrypted.Value;
        }

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId ?? Guid.Empty;
        IReadOnlyCollection<Guid>? allowedIds = null;
        if (tenantId != Guid.Empty)
        {
            var targets = await _resources.GetAllTargetsAsync(tenantId, ct);
            var scopeTargets = targets
                .Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId))
                .ToList();
            allowedIds = await _scopeGuard.GetAccessibleResourceIdsAsync(
                tenantId,
                scopeTargets,
                ct
            );
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            reservationId,
            allowedIds,
            ct
        );

        var dtos = _mapper.Map<List<BookingRequestListResponse>>(items);
        return new PagedResult<BookingRequestListResponse>(dtos, totalCount, page, pageSize);
    }
}

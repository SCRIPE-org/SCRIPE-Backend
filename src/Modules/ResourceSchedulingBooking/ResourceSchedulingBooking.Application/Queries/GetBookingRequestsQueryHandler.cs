using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.DTOs;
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

    public GetBookingRequestsQueryHandler(
        IBookingRequestRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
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

        var dtos = _mapper.Map<List<BookingRequestListResponse>>(items);
        return new PagedResult<BookingRequestListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

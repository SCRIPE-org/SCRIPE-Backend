using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

public sealed class GetOperationsCalendarQueryHandler
    : IRequestHandler<GetOperationsCalendarQuery, Result<OperationsCalendarResponse>>
{
    public const int MaxResources = 50;
    public const int MaxBlocks = 500;

    private readonly IReservationRepository _reservations;
    private readonly IIdEncryptionService _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;

    public GetOperationsCalendarQueryHandler(
        IReservationRepository reservations,
        IIdEncryptionService ids,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILocalizer localizer)
    {
        _reservations = reservations;
        _ids = ids;
        _currentUser = currentUser;
        _clock = clock;
        _l = localizer;
    }

    public async Task<Result<OperationsCalendarResponse>> Handle(
        GetOperationsCalendarQuery request,
        CancellationToken ct)
    {
        if (!_currentUser.EffectiveTenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["operationsCalendar.tenantRequired"]);
        if (!request.DateLocal.HasValue)
            return Error.Validation(ErrorCodes.Required, _l["operationsCalendar.dateRequired"]);

        var publicResourceIds = request.ResourceIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (publicResourceIds.Length is < 1 or > MaxResources)
            return Error.Validation(ErrorCodes.Range, _l["operationsCalendar.resourceBounds"]);

        var resourceIds = new List<Guid>(publicResourceIds.Length);
        foreach (var publicId in publicResourceIds)
        {
            var resourceId = _ids.TryDecrypt(publicId);
            if (!resourceId.HasValue || resourceId.Value == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _l["operationsCalendar.resourceInvalid"]);
            resourceIds.Add(resourceId.Value);
        }

        var zoneResult = TimeZoneContext.Create(request.TimeZoneId);
        if (!zoneResult.IsSuccess) return zoneResult.Error;
        var startLocal = request.DateLocal.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var endLocal = request.DateLocal.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var fromResult = zoneResult.Value.ToUtc(startLocal);
        if (!fromResult.IsSuccess) return fromResult.Error;
        var toResult = zoneResult.Value.ToUtc(endLocal);
        if (!toResult.IsSuccess) return toResult.Error;

        var asOfUtc = _clock.UtcNow;
        var page = await _reservations.GetOperationsCalendarAllocationsAsync(
            resourceIds, fromResult.Value, toResult.Value, asOfUtc, MaxBlocks, ct);
        var blocks = page.Items.Select(item => new OperationsCalendarBlockResponse(
            _ids.Encrypt(item.Reservation.Id),
            item.Reservation.ReservationNumber,
            _ids.Encrypt(item.Reservation.ResourceId),
            item.Reservation.Status,
            item.Reservation.RequestedStartUtc,
            item.Reservation.RequestedEndUtc,
            item.Reservation.Quantity,
            _ids.Encrypt(item.Reservation.CustomerPartyId),
            item.HoldExpiresAtUtc)).ToList();

        return Result.Success(new OperationsCalendarResponse(
            request.DateLocal.Value,
            request.TimeZoneId,
            fromResult.Value,
            toResult.Value,
            asOfUtc,
            page.IsTruncated,
            blocks));
    }
}

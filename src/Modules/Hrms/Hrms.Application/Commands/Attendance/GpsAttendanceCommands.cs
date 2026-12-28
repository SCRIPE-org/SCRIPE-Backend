using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Attendance;

public sealed record RecordGpsCheckInCommand(GpsPunchRequest Request)
    : ICommand<GpsAttendanceResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed record RecordGpsCheckOutCommand(GpsPunchRequest Request)
    : ICommand<GpsAttendanceResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class GpsPunchRequestValidator : AbstractValidator<GpsPunchRequest>
{
    public GpsPunchRequestValidator()
    {
        RuleFor(x => x.StaffMemberId).NotEmpty();
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.AccuracyMeters).GreaterThanOrEqualTo(0m).When(x => x.AccuracyMeters.HasValue);
        RuleFor(x => x.GeofenceOverrideReason).MaximumLength(500);
        RuleFor(x => x.DeviceInfo).MaximumLength(250);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class RecordGpsCheckInCommandHandler(
    IAttendanceRecordRepository attendanceRepo,
    IStaffMemberRepository staffRepo,
    IConstructionSiteRepository siteRepo,
    IProjectStaffAssignmentRepository assignmentRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<RecordGpsCheckInCommand, Result<GpsAttendanceResponse>>
{
    public async Task<Result<GpsAttendanceResponse>> Handle(
        RecordGpsCheckInCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var staffId = enc.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue)
            return Error.Validation("InvalidStaffMemberId", "Invalid employee ID.");
        var staff = await staffRepo.GetByIdAsync(staffId.Value, ct);
        if (staff is null || staff.TenantId != tenantId)
            return Error.NotFound("StaffNotFound", "Employee not found.");

        if (!GpsDistanceCalculator.AreValidCoordinates(req.Latitude, req.Longitude))
            return Error.Validation(
                "GpsLocationUnavailable",
                "Valid GPS latitude and longitude are required for GPS check-in."
            );

        var serverNowUtc = DateTimeOffset.UtcNow;
        var todayUtc = DateOnly.FromDateTime(serverNowUtc.UtcDateTime);

        ConstructionSite? site = null;
        if (!string.IsNullOrWhiteSpace(req.ConstructionSiteId))
        {
            var siteId = enc.TryDecrypt(req.ConstructionSiteId);
            if (!siteId.HasValue)
                return Error.Validation("InvalidSiteId", "Invalid construction site ID.");
            site = await siteRepo.GetByIdAsync(siteId.Value, ct);
            if (site is null || site.TenantId != tenantId)
                return Error.NotFound("SiteNotFound", "Construction site not found.");
        }
        else
        {
            var primaryAssignment = await assignmentRepo.GetPrimaryActiveForStaffAsync(
                staff.Id,
                todayUtc,
                ct
            );
            site = primaryAssignment?.ConstructionSite;
        }

        var tzId = !string.IsNullOrWhiteSpace(site?.TimeZone) ? site!.TimeZone : "Africa/Cairo";
        var localDate = ResolveLocalDate(serverNowUtc, tzId);

        var (geofenceStatus, distanceMeters) = GpsDistanceCalculator.EvaluateSiteGeofence(
            site,
            req.Latitude,
            req.Longitude
        );

        if (
            geofenceStatus == GeofenceValidationStatus.OutsideGeofence
            && !req.FlagOutsideGeofenceForReview
        )
        {
            return Error.Validation(
                "OutsideSiteGeofence",
                $"Check-in rejected: you are {distanceMeters:0.#}m away from '{site?.Name}' (allowed radius: {site?.GeofenceRadiusMeters}m)."
            );
        }

        var existing = await attendanceRepo.GetByStaffMemberAndDateAsync(staff.Id, localDate, ct);
        if (existing is not null && existing.CheckInTime.HasValue)
            return Error.Conflict(
                "AlreadyCheckedIn",
                $"Employee already checked in on {localDate:yyyy-MM-dd}."
            );

        var record = existing ?? new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff.Id,
            Date = localDate,
        };

        record.CheckInTime = serverNowUtc;
        record.Source = AttendanceSource.MobileGps;
        record.Timezone = tzId;
        record.ProjectId = site?.ProjectId;
        record.ConstructionSiteId = site?.Id;
        record.CheckInLatitude = req.Latitude;
        record.CheckInLongitude = req.Longitude;
        record.CheckInAccuracyMeters = req.AccuracyMeters;
        record.CheckInDistanceMeters = distanceMeters;
        record.CheckInGeofenceStatus = geofenceStatus;
        record.DeviceInfo = req.DeviceInfo?.Trim();
        record.Notes = req.Notes?.Trim();

        if (geofenceStatus == GeofenceValidationStatus.OutsideGeofence)
        {
            record.Status = AttendanceStatus.NeedsReview;
            record.GeofenceOverrideReason = req.GeofenceOverrideReason?.Trim()
                ?? "Outside geofence check-in flagged for supervisor review.";
        }
        else
        {
            record.Status = AttendanceStatus.Incomplete;
        }

        if (existing is null)
            await attendanceRepo.AddAsync(record, ct);
        else
            attendanceRepo.Update(record);

        await uow.SaveChangesAsync(ct);

        var msg = geofenceStatus == GeofenceValidationStatus.InsideGeofence
            ? $"GPS check-in verified inside geofence ({distanceMeters:0.#}m from site)."
            : geofenceStatus == GeofenceValidationStatus.OutsideGeofence
                ? $"GPS check-in flagged for review ({distanceMeters:0.#}m outside allowed {site?.GeofenceRadiusMeters}m radius)."
                : "GPS check-in recorded.";

        return new GpsAttendanceResponse(
            enc.Encrypt(record.Id),
            enc.Encrypt(staff.Id),
            record.Date,
            record.CheckInTime,
            record.CheckOutTime,
            record.TotalWorkedHours,
            record.Status,
            record.Source,
            site is not null ? enc.Encrypt(site.ProjectId) : null,
            site?.Project?.Name,
            site is not null ? enc.Encrypt(site.Id) : null,
            site?.Name,
            geofenceStatus,
            distanceMeters,
            site?.GeofenceRadiusMeters,
            record.Timezone,
            msg
        );
    }

    internal static DateOnly ResolveLocalDate(DateTimeOffset utcNow, string tzId)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, tz).DateTime);
        }
        catch
        {
            return DateOnly.FromDateTime(utcNow.UtcDateTime);
        }
    }
}

public sealed class RecordGpsCheckOutCommandHandler(
    IAttendanceRecordRepository attendanceRepo,
    IStaffMemberRepository staffRepo,
    IConstructionSiteRepository siteRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<RecordGpsCheckOutCommand, Result<GpsAttendanceResponse>>
{
    public async Task<Result<GpsAttendanceResponse>> Handle(
        RecordGpsCheckOutCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var staffId = enc.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue)
            return Error.Validation("InvalidStaffMemberId", "Invalid employee ID.");
        var staff = await staffRepo.GetByIdAsync(staffId.Value, ct);
        if (staff is null || staff.TenantId != tenantId)
            return Error.NotFound("StaffNotFound", "Employee not found.");

        if (!GpsDistanceCalculator.AreValidCoordinates(req.Latitude, req.Longitude))
            return Error.Validation(
                "GpsLocationUnavailable",
                "Valid GPS latitude and longitude are required for GPS check-out."
            );

        var serverNowUtc = DateTimeOffset.UtcNow;

        ConstructionSite? site = null;
        if (!string.IsNullOrWhiteSpace(req.ConstructionSiteId))
        {
            var siteId = enc.TryDecrypt(req.ConstructionSiteId);
            if (!siteId.HasValue)
                return Error.Validation("InvalidSiteId", "Invalid construction site ID.");
            site = await siteRepo.GetByIdAsync(siteId.Value, ct);
            if (site is null || site.IsDeleted || site.TenantId != tenantId)
                return Error.NotFound("SiteNotFound", "Construction site not found.");
        }

        var tzId = !string.IsNullOrWhiteSpace(site?.TimeZone) ? site!.TimeZone : "Africa/Cairo";
        var localDate = RecordGpsCheckInCommandHandler.ResolveLocalDate(serverNowUtc, tzId);

        var record = await attendanceRepo.GetByStaffMemberAndDateAsync(staff.Id, localDate, ct)
            ?? await attendanceRepo.GetByStaffMemberAndDateAsync(staff.Id, localDate.AddDays(-1), ct);
        if (record is null || !record.CheckInTime.HasValue)
            return Error.NotFound(
                "NoOpenCheckIn",
                "No active GPS check-in found for today. Check in first."
            );
        if (record.CheckOutTime.HasValue)
            return Error.Conflict("AlreadyCheckedOut", "Employee has already checked out.");

        if (site is null && record.ConstructionSiteId.HasValue)
        {
            site = await siteRepo.GetByIdAsync(record.ConstructionSiteId.Value, ct);
            if (site is not null && site.TenantId != tenantId)
                site = null;
        }

        var (geofenceStatus, distanceMeters) = GpsDistanceCalculator.EvaluateSiteGeofence(
            site,
            req.Latitude,
            req.Longitude
        );

        if (
            geofenceStatus == GeofenceValidationStatus.OutsideGeofence
            && !req.FlagOutsideGeofenceForReview
        )
        {
            return Error.Validation(
                "OutsideSiteGeofence",
                $"Check-out rejected: you are {distanceMeters:0.#}m away from '{site?.Name}' (allowed radius: {site?.GeofenceRadiusMeters}m)."
            );
        }

        record.CheckOutTime = serverNowUtc;
        record.CheckOutLatitude = req.Latitude;
        record.CheckOutLongitude = req.Longitude;
        record.CheckOutAccuracyMeters = req.AccuracyMeters;
        record.CheckOutDistanceMeters = distanceMeters;
        record.CheckOutGeofenceStatus = geofenceStatus;
        record.TotalWorkedHours = Math.Round(
            (decimal)Math.Max(0, (serverNowUtc - record.CheckInTime.Value).TotalHours),
            2,
            MidpointRounding.AwayFromZero
        );

        if (
            geofenceStatus == GeofenceValidationStatus.OutsideGeofence
            || record.CheckInGeofenceStatus == GeofenceValidationStatus.OutsideGeofence
        )
        {
            record.Status = AttendanceStatus.NeedsReview;
            if (!string.IsNullOrWhiteSpace(req.GeofenceOverrideReason))
                record.GeofenceOverrideReason = req.GeofenceOverrideReason.Trim();
        }
        else
        {
            record.Status = AttendanceStatus.Present;
        }

        attendanceRepo.Update(record);
        await uow.SaveChangesAsync(ct);

        var msg = geofenceStatus == GeofenceValidationStatus.InsideGeofence
            ? $"GPS check-out verified ({record.TotalWorkedHours:0.00} hrs worked)."
            : $"GPS check-out recorded ({record.TotalWorkedHours:0.00} hrs worked).";

        return new GpsAttendanceResponse(
            enc.Encrypt(record.Id),
            enc.Encrypt(staff.Id),
            record.Date,
            record.CheckInTime,
            record.CheckOutTime,
            record.TotalWorkedHours,
            record.Status,
            record.Source,
            site is not null ? enc.Encrypt(site.ProjectId) : null,
            site?.Project?.Name,
            site is not null ? enc.Encrypt(site.Id) : null,
            site?.Name,
            geofenceStatus,
            distanceMeters,
            site?.GeofenceRadiusMeters,
            record.Timezone,
            msg
        );
    }
}

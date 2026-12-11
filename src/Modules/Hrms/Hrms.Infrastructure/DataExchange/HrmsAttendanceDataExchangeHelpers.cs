using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.DataExchange;

/// <summary>
/// Shared parsing, timezone resolution, clock-in/out ordering, and batch-preloading helpers
/// for <see cref="HrmsAttendanceDataExchangeProvider"/> and <see cref="HrmsAttendanceBatchPreviewService"/>.
/// </summary>
internal static class HrmsAttendanceDataExchangeHelpers
{
    public const int MaxBatchSize = 500;
    private const int SqlInChunkSize = 200;

    private static readonly string[] TimeOnlyFormats =
    [
        "HH:mm",
        "H:mm",
        "HH:mm:ss",
        "H:mm:ss",
        "HH:mm:ss.fff",
        "hh:mm tt",
        "h:mm tt",
        "hh:mm:ss tt",
        "h:mm:ss tt",
    ];

    private static readonly string[] ExplicitDateFormats =
    [
        "yyyy-MM-dd",
        "yyyy/MM/dd",
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
    ];

    public static string? GetValue(
        IReadOnlyDictionary<string, string?> values,
        string key,
        params string[] aliases
    )
    {
        if (TryGetClean(values, key, out var primary))
            return primary;

        foreach (var alias in aliases)
        {
            if (TryGetClean(values, alias, out var alt))
                return alt;
        }

        return null;
    }

    private static bool TryGetClean(
        IReadOnlyDictionary<string, string?> values,
        string key,
        out string? clean
    )
    {
        if (!values.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            clean = null;
            return false;
        }

        var normalized = SpreadsheetValueNormalizer.ApplyTransform(raw, transform: null);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            clean = null;
            return false;
        }

        clean = normalized;
        return true;
    }

    public static DataExchangeRowValidationError Error(
        DataExchangeRowPayload row,
        string columnKey,
        string errorCode,
        string message
    ) => new(row.RowNumber, row.SheetName, columnKey, errorCode, message);

    public static DataExchangeRowOutcome RejectedOutcome(
        DataExchangeRowPayload row,
        string errorCode,
        string errorColumn,
        string errorMessage
    ) =>
        new(
            row.RowNumber,
            Success: false,
            EntityId: null,
            WasCreated: false,
            ExternalKey: row.ExternalKey,
            ErrorCode: errorCode,
            ErrorColumn: errorColumn,
            ErrorMessage: errorMessage
        );

    public static bool TryResolveTimeZone(string? timeZoneId, out TimeZoneInfo tz)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            tz = TimeZoneInfo.Utc;
            return true;
        }

        var trimmed = timeZoneId.Trim();
        if (
            trimmed.Equals("UTC", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Z", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("GMT", StringComparison.OrdinalIgnoreCase)
        )
        {
            tz = TimeZoneInfo.Utc;
            return true;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out tz!))
            return true;

        if (
            TimeZoneInfo.TryConvertIanaIdToWindowsId(trimmed, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out tz!)
        )
        {
            return true;
        }

        if (
            TimeZoneInfo.TryConvertWindowsIdToIanaId(trimmed, out var ianaId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out tz!)
        )
        {
            return true;
        }

        tz = TimeZoneInfo.Utc;
        return false;
    }

    public static bool TryParseAttendanceDate(string? raw, string? timeZoneId, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var normalized = SpreadsheetValueNormalizer.NormalizeDigits(
            SpreadsheetValueNormalizer.ApplyTransform(raw, transform: null) ?? string.Empty
        );
        if (string.IsNullOrWhiteSpace(normalized))
            return false;

        if (
            DateOnly.TryParseExact(
                normalized,
                ExplicitDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date
            )
        )
        {
            return true;
        }

        // Handle ISO timestamps emitted by DataExchangeMappingHelper (DataExchangeColumnType.Date)
        // by converting back to the caller's wall-clock timezone so UTC+N dates do not shift backward.
        if (
            DateTimeOffset.TryParse(
                normalized,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var dto
            )
        )
        {
            var tz = TryResolveTimeZone(timeZoneId, out var resolved) ? resolved : TimeZoneInfo.Utc;
            var localDt = TimeZoneInfo.ConvertTime(dto, tz);
            date = DateOnly.FromDateTime(localDt.DateTime);
            return true;
        }

        if (
            SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
                normalized,
                explicitFormat: null,
                sourceTimeZoneId: timeZoneId,
                out var utcDt
            )
        )
        {
            var tz = TryResolveTimeZone(timeZoneId, out var resolved) ? resolved : TimeZoneInfo.Utc;
            var localDt = TimeZoneInfo.ConvertTimeFromUtc(utcDt, tz);
            date = DateOnly.FromDateTime(localDt);
            return true;
        }

        return false;
    }

    public static bool TryParsePunchTime(
        DateOnly date,
        string? raw,
        TimeZoneInfo tz,
        out DateTimeOffset? punchUtc,
        out bool isTimeOnly
    )
    {
        punchUtc = null;
        isTimeOnly = false;

        if (string.IsNullOrWhiteSpace(raw))
            return true;

        var normalized = SpreadsheetValueNormalizer.NormalizeDigits(
            SpreadsheetValueNormalizer.ApplyTransform(raw, transform: null) ?? string.Empty
        );
        if (string.IsNullOrWhiteSpace(normalized))
            return true;

        if (
            TimeOnly.TryParseExact(
                normalized,
                TimeOnlyFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var timeOnly
            )
        )
        {
            isTimeOnly = true;
            var localDt = date.ToDateTime(timeOnly, DateTimeKind.Unspecified);
            var utc = TimeZoneInfo.ConvertTimeToUtc(localDt, tz);
            punchUtc = new DateTimeOffset(utc, TimeSpan.Zero);
            return true;
        }

        if (
            SpreadsheetValueNormalizer.TryParseDateTimeUtcStrict(
                normalized,
                explicitFormat: null,
                sourceTimeZoneId: tz.Id,
                out var utcDt
            )
        )
        {
            punchUtc = new DateTimeOffset(DateTime.SpecifyKind(utcDt, DateTimeKind.Utc));
            return true;
        }

        if (
            DateTimeOffset.TryParse(
                normalized,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dto
            )
        )
        {
            punchUtc = dto.ToUniversalTime();
            return true;
        }

        return false;
    }

    public static bool TryNormalizePunchPair(
        DateOnly date,
        string? rawCheckIn,
        string? rawCheckOut,
        TimeZoneInfo tz,
        ShiftTemplate? shiftTemplate,
        out DateTimeOffset? checkInUtc,
        out DateTimeOffset? checkOutUtc,
        out string errorCode,
        out string errorColumn,
        out string errorMessage
    )
    {
        checkInUtc = null;
        checkOutUtc = null;
        errorCode = string.Empty;
        errorColumn = string.Empty;
        errorMessage = string.Empty;

        if (!TryParsePunchTime(date, rawCheckIn, tz, out checkInUtc, out _))
        {
            errorCode = "INVALID_CHECK_IN_TIME";
            errorColumn = "CheckInTime";
            errorMessage =
                $"Invalid CheckInTime '{rawCheckIn}'. Expected HH:mm, HH:mm:ss, or ISO-8601 timestamp.";
            return false;
        }

        if (!TryParsePunchTime(date, rawCheckOut, tz, out checkOutUtc, out var checkOutIsTimeOnly))
        {
            errorCode = "INVALID_CHECK_OUT_TIME";
            errorColumn = "CheckOutTime";
            errorMessage =
                $"Invalid CheckOutTime '{rawCheckOut}'. Expected HH:mm, HH:mm:ss, or ISO-8601 timestamp.";
            return false;
        }

        if (checkInUtc.HasValue && checkOutUtc.HasValue && checkOutUtc.Value < checkInUtc.Value)
        {
            if (checkOutIsTimeOnly)
            {
                if (shiftTemplate is { IsOvernight: false })
                {
                    errorCode = "INVALID_TIME_RANGE";
                    errorColumn = "CheckOutTime";
                    errorMessage =
                        "CheckOutTime cannot be earlier than CheckInTime for a non-overnight shift.";
                    return false;
                }

                checkOutUtc = checkOutUtc.Value.AddDays(1);
            }
            else
            {
                errorCode = "INVALID_TIME_RANGE";
                errorColumn = "CheckOutTime";
                errorMessage = "CheckOutTime cannot be earlier than CheckInTime.";
                return false;
            }
        }

        if (
            checkInUtc.HasValue
            && checkOutUtc.HasValue
            && (checkOutUtc.Value - checkInUtc.Value).TotalHours > 24
        )
        {
            errorCode = "INVALID_TIME_RANGE";
            errorColumn = "CheckOutTime";
            errorMessage = "Attendance shift duration cannot exceed 24 hours.";
            return false;
        }

        return true;
    }

    public static async Task<Dictionary<string, StaffMember>> BatchLoadStaffByEmployeeCodesAsync(
        HrmsDbContext db,
        Guid tenantId,
        IEnumerable<string> employeeCodes,
        CancellationToken ct
    )
    {
        var lowerCodes = employeeCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var map = new Dictionary<string, StaffMember>(StringComparer.OrdinalIgnoreCase);
        if (lowerCodes.Count == 0)
            return map;

        foreach (var chunk in lowerCodes.Chunk(SqlInChunkSize))
        {
            var codeBatch = chunk.ToList();
            var matches = await db
                .StaffMembers.AsNoTracking()
                .Where(s =>
                    !s.IsDeleted
                    && s.TenantId == tenantId
                    && codeBatch.Contains(s.EmployeeCode.ToLower())
                )
                .ToListAsync(ct);

            foreach (var staff in matches)
            {
                if (!string.IsNullOrWhiteSpace(staff.EmployeeCode))
                    map.TryAdd(staff.EmployeeCode.Trim(), staff);
            }
        }

        return map;
    }

    public static async Task<(
        bool IsTenantWide,
        HashSet<Guid> AllowedBranchIds
    )> ResolveBatchBranchAccessAsync(
        IOperationalScopeAccessResolver? scopeResolver,
        ICurrentUser? currentUser,
        Guid tenantId,
        IEnumerable<StaffMember> staffMembers,
        CancellationToken ct
    )
    {
        if (scopeResolver is null || currentUser is null)
            return (false, new HashSet<Guid>());

        if (
            await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                scopeResolver,
                currentUser,
                ct,
                tenantId
            )
        )
        {
            return (true, new HashSet<Guid>());
        }

        var candidateBranches = staffMembers
            .Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
            .Select(s => s.HomeBranchId!.Value)
            .Distinct()
            .ToList();

        if (candidateBranches.Count == 0)
            return (false, new HashSet<Guid>());

        var allowed = await scopeResolver.GetAccessibleBranchIdsAsync(
            tenantId,
            candidateBranches,
            HrmsBranchScopeHelper.BranchOverridePermission,
            ct
        );

        return (false, allowed.ToHashSet());
    }

    public static bool CanAccessStaffInBatch(
        StaffMember staff,
        bool isTenantWide,
        IReadOnlySet<Guid> allowedBranchIds
    ) =>
        isTenantWide
        || (
            staff.HomeBranchId is { } branchId
            && branchId != Guid.Empty
            && allowedBranchIds.Contains(branchId)
        );

    public static async Task<
        List<(DateOnly StartDate, DateOnly EndDate, string Name)>
    > BatchLoadClosedPayrollPeriodsAsync(
        HrmsDbContext db,
        Guid tenantId,
        DateOnly minDate,
        DateOnly maxDate,
        CancellationToken ct
    )
    {
        var locked = await db
            .PayrollPeriods.AsNoTracking()
            .Where(p =>
                !p.IsDeleted
                && p.TenantId == tenantId
                && p.StartDate <= maxDate
                && p.EndDate >= minDate
                && (
                    p.Status == PayrollPeriodStatus.Closed
                    || p.PayrollRuns.Any(r =>
                        !r.IsDeleted && r.Status == PayrollRunStatus.Finalized
                    )
                )
            )
            .Select(p => new
            {
                p.StartDate,
                p.EndDate,
                p.Name,
            })
            .ToListAsync(ct);

        return locked.Select(p => (p.StartDate, p.EndDate, p.Name)).ToList();
    }

    public static string? FindLockedPayrollPeriodName(
        DateOnly date,
        IReadOnlyList<(DateOnly StartDate, DateOnly EndDate, string Name)> lockedPeriods
    )
    {
        foreach (var period in lockedPeriods)
        {
            if (date >= period.StartDate && date <= period.EndDate)
                return string.IsNullOrWhiteSpace(period.Name)
                    ? $"{period.StartDate:yyyy-MM-dd}..{period.EndDate:yyyy-MM-dd}"
                    : period.Name;
        }

        return null;
    }

    public static async Task<Dictionary<string, ShiftTemplate>> BatchLoadShiftTemplatesByCodeAsync(
        HrmsDbContext db,
        Guid tenantId,
        IEnumerable<string> shiftCodes,
        CancellationToken ct
    )
    {
        var lowerCodes = shiftCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var map = new Dictionary<string, ShiftTemplate>(StringComparer.OrdinalIgnoreCase);
        if (lowerCodes.Count == 0)
            return map;

        foreach (var chunk in lowerCodes.Chunk(SqlInChunkSize))
        {
            var codeBatch = chunk.ToList();
            var shifts = await db
                .ShiftTemplates.AsNoTracking()
                .Where(s =>
                    !s.IsDeleted && s.TenantId == tenantId && codeBatch.Contains(s.Code.ToLower())
                )
                .ToListAsync(ct);

            foreach (var shift in shifts)
            {
                if (!string.IsNullOrWhiteSpace(shift.Code))
                    map.TryAdd(shift.Code.Trim(), shift);
            }
        }

        return map;
    }

    public static async Task<
        Dictionary<(Guid StaffMemberId, DateOnly Date), StaffShiftAssignment>
    > BatchLoadShiftAssignmentsAsync(
        HrmsDbContext db,
        Guid tenantId,
        IEnumerable<Guid> staffIds,
        DateOnly minDate,
        DateOnly maxDate,
        CancellationToken ct
    )
    {
        var distinctStaff = staffIds.Distinct().ToList();
        var map = new Dictionary<(Guid StaffMemberId, DateOnly Date), StaffShiftAssignment>();
        if (distinctStaff.Count == 0)
            return map;

        foreach (var chunk in distinctStaff.Chunk(SqlInChunkSize))
        {
            var idBatch = chunk.ToList();
            var items = await db
                .StaffShiftAssignments.AsNoTracking()
                .Include(a => a.ShiftTemplate)
                .Where(a =>
                    !a.IsDeleted
                    && a.TenantId == tenantId
                    && idBatch.Contains(a.StaffMemberId)
                    && a.Date >= minDate
                    && a.Date <= maxDate
                )
                .ToListAsync(ct);

            foreach (var item in items)
                map.TryAdd((item.StaffMemberId, item.Date), item);
        }

        return map;
    }

    public static async Task<
        Dictionary<Guid, List<StaffScheduleAssignment>>
    > BatchLoadScheduleAssignmentsAsync(
        HrmsDbContext db,
        Guid tenantId,
        IEnumerable<Guid> staffIds,
        DateOnly minDate,
        DateOnly maxDate,
        CancellationToken ct
    )
    {
        var distinctStaff = staffIds.Distinct().ToList();
        var map = new Dictionary<Guid, List<StaffScheduleAssignment>>();
        if (distinctStaff.Count == 0)
            return map;

        foreach (var chunk in distinctStaff.Chunk(SqlInChunkSize))
        {
            var idBatch = chunk.ToList();
            var items = await db
                .StaffScheduleAssignments.AsNoTracking()
                .Include(a => a.WorkSchedule)
                    .ThenInclude(w => w.Days)
                .Where(a =>
                    !a.IsDeleted
                    && a.TenantId == tenantId
                    && a.IsActive
                    && a.IsPrimary
                    && idBatch.Contains(a.StaffMemberId)
                    && a.EffectiveStartDate <= maxDate
                    && (a.EffectiveEndDate == null || a.EffectiveEndDate >= minDate)
                )
                .OrderByDescending(a => a.EffectiveStartDate)
                .ToListAsync(ct);

            foreach (var item in items)
            {
                if (!map.TryGetValue(item.StaffMemberId, out var list))
                {
                    list = [];
                    map[item.StaffMemberId] = list;
                }
                list.Add(item);
            }
        }

        return map;
    }

    public static async Task<
        Dictionary<(Guid StaffMemberId, DateOnly Date), AttendanceRecord>
    > BatchLoadAttendanceRecordsAsync(
        HrmsDbContext db,
        Guid tenantId,
        IEnumerable<Guid> staffIds,
        DateOnly minDate,
        DateOnly maxDate,
        bool asNoTracking,
        CancellationToken ct
    )
    {
        var distinctStaff = staffIds.Distinct().ToList();
        var map = new Dictionary<(Guid StaffMemberId, DateOnly Date), AttendanceRecord>();
        if (distinctStaff.Count == 0)
            return map;

        foreach (var chunk in distinctStaff.Chunk(SqlInChunkSize))
        {
            var idBatch = chunk.ToList();
            IQueryable<AttendanceRecord> query = db.AttendanceRecords;
            if (asNoTracking)
                query = query.AsNoTracking();

            var items = await query
                .Where(r =>
                    !r.IsDeleted
                    && r.TenantId == tenantId
                    && idBatch.Contains(r.StaffMemberId)
                    && r.Date >= minDate
                    && r.Date <= maxDate
                )
                .ToListAsync(ct);

            foreach (var item in items)
                map.TryAdd((item.StaffMemberId, item.Date), item);
        }

        return map;
    }

    public static ShiftTemplate? BuildEffectiveShiftTemplate(
        ShiftTemplate? explicitShift,
        StaffShiftAssignment? assignment
    )
    {
        if (explicitShift is not null)
            return explicitShift;

        if (assignment?.ShiftTemplate is null || assignment.ShiftTemplate.IsDeleted)
            return null;

        var baseShift = assignment.ShiftTemplate;
        if (!baseShift.IsActive)
            return null;

        if (!assignment.CustomStartTime.HasValue && !assignment.CustomEndTime.HasValue)
            return baseShift;

        var start = assignment.CustomStartTime?.ToTimeSpan() ?? baseShift.StartTime;
        var end = assignment.CustomEndTime?.ToTimeSpan() ?? baseShift.EndTime;
        var isOvernight = end < start;
        var gross = isOvernight ? (TimeSpan.FromHours(24) - start) + end : end - start;
        var netHours = Math.Max(
            0m,
            Math.Round((decimal)(gross.TotalMinutes - baseShift.BreakMinutes) / 60m, 2)
        );

        return new ShiftTemplate
        {
            Id = baseShift.Id,
            TenantId = baseShift.TenantId,
            Name = baseShift.Name,
            Code = baseShift.Code,
            StartTime = start,
            EndTime = end,
            IsOvernight = isOvernight,
            BreakMinutes = baseShift.BreakMinutes,
            DurationHours = netHours > 0m ? netHours : baseShift.DurationHours,
            GraceLateMinutes = baseShift.GraceLateMinutes,
            GraceEarlyDepartureMinutes = baseShift.GraceEarlyDepartureMinutes,
            IsActive = baseShift.IsActive,
        };
    }

    public static WorkSchedule? ResolveEffectiveWorkSchedule(
        Guid staffId,
        DateOnly date,
        IReadOnlyDictionary<Guid, List<StaffScheduleAssignment>> scheduleMap
    )
    {
        if (!scheduleMap.TryGetValue(staffId, out var assignments))
            return null;

        var match = assignments.FirstOrDefault(a =>
            a.EffectiveStartDate <= date
            && (a.EffectiveEndDate == null || a.EffectiveEndDate >= date)
            && a.WorkSchedule is { IsDeleted: false, IsActive: true }
        );

        return match?.WorkSchedule;
    }

    public static string? FormatUtcTimestamp(DateTimeOffset? timestamp)
    {
        if (!timestamp.HasValue)
            return null;

        return timestamp
            .Value.ToUniversalTime()
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    public static string? FormatUtcTimestamp(DateTime? timestamp)
    {
        if (!timestamp.HasValue)
            return null;

        var utc =
            timestamp.Value.Kind == DateTimeKind.Local
                ? timestamp.Value.ToUniversalTime()
                : timestamp.Value;
        return utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}

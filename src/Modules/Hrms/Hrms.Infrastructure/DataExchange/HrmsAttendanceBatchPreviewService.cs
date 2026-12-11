using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.Persistence;

namespace Hrms.Infrastructure.DataExchange;

/// <summary>
/// Batch-preloaded attendance CSV preview evaluator backed by <see cref="ISpreadsheetStreamEngine"/>
/// and <see cref="HrmsAttendanceDataExchangeHelpers"/> (zero duplicate CSV parsing, zero N+1 queries).
/// </summary>
public sealed class HrmsAttendanceBatchPreviewService(
    HrmsDbContext db,
    ISpreadsheetStreamEngine streamEngine,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption,
    IOperationalScopeAccessResolver? scopeResolver = null
) : IHrmsAttendanceBatchPreviewService
{
    public async Task<Result<CsvAttendanceImportPreviewResponse>> PreviewCsvAsync(
        string csvContent,
        string defaultTimezone = "UTC",
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(csvContent))
        {
            return Result<CsvAttendanceImportPreviewResponse>.Success(
                new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, [])
            );
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(currentUser, null);
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var parsedRows = new List<SpreadsheetRow>();
        await using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(csvContent)))
        {
            await foreach (
                var row in streamEngine.ReadRowsAsync(ms, "attendance-preview.csv", null, ct)
            )
            {
                parsedRows.Add(row);
            }
        }

        if (parsedRows.Count == 0)
        {
            return Result<CsvAttendanceImportPreviewResponse>.Success(
                new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, [])
            );
        }

        var evaluations = new List<CsvAttendanceRowEvaluation>(parsedRows.Count);
        var seenKeys = new HashSet<(Guid StaffId, DateOnly Date)>();
        int valid = 0,
            invalid = 0,
            duplicates = 0,
            conflicts = 0;

        foreach (var batch in parsedRows.Chunk(HrmsAttendanceDataExchangeHelpers.MaxBatchSize))
        {
            var employeeCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var shiftCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dates = new List<DateOnly>();

            foreach (var r in batch)
            {
                var empCode = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "EmployeeCode",
                    "employee_code",
                    "emp_code",
                    "staff_code",
                    "code"
                );
                if (!string.IsNullOrWhiteSpace(empCode))
                    employeeCodes.Add(empCode);

                var shiftCode = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "ShiftCode",
                    "shift_code",
                    "shift",
                    "shift_template_code"
                );
                if (!string.IsNullOrWhiteSpace(shiftCode))
                    shiftCodes.Add(shiftCode);

                var rawDate = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "Date",
                    "attendance_date",
                    "punch_date",
                    "work_date"
                );
                if (
                    HrmsAttendanceDataExchangeHelpers.TryParseAttendanceDate(
                        rawDate,
                        defaultTimezone,
                        out var d
                    )
                )
                {
                    dates.Add(d);
                }
            }

            var staffMap =
                await HrmsAttendanceDataExchangeHelpers.BatchLoadStaffByEmployeeCodesAsync(
                    db,
                    tenantId.Value,
                    employeeCodes,
                    ct
                );

            var (isTenantWide, allowedBranchIds) =
                await HrmsAttendanceDataExchangeHelpers.ResolveBatchBranchAccessAsync(
                    scopeResolver,
                    currentUser,
                    tenantId.Value,
                    staffMap.Values,
                    ct
                );

            var accessibleStaffIds = staffMap
                .Values.Where(s =>
                    HrmsAttendanceDataExchangeHelpers.CanAccessStaffInBatch(
                        s,
                        isTenantWide,
                        allowedBranchIds
                    )
                )
                .Select(s => s.Id)
                .Distinct()
                .ToList();

            var minDate = dates.Count > 0 ? dates.Min() : DateOnly.MinValue;
            var maxDate = dates.Count > 0 ? dates.Max() : DateOnly.MinValue;

            var lockedPeriods =
                dates.Count > 0
                    ? await HrmsAttendanceDataExchangeHelpers.BatchLoadClosedPayrollPeriodsAsync(
                        db,
                        tenantId.Value,
                        minDate,
                        maxDate,
                        ct
                    )
                    : [];

            var shiftTemplatesByCode =
                await HrmsAttendanceDataExchangeHelpers.BatchLoadShiftTemplatesByCodeAsync(
                    db,
                    tenantId.Value,
                    shiftCodes,
                    ct
                );

            var shiftAssignments =
                dates.Count > 0
                    ? await HrmsAttendanceDataExchangeHelpers.BatchLoadShiftAssignmentsAsync(
                        db,
                        tenantId.Value,
                        accessibleStaffIds,
                        minDate,
                        maxDate,
                        ct
                    )
                    : [];

            var scheduleAssignments =
                dates.Count > 0
                    ? await HrmsAttendanceDataExchangeHelpers.BatchLoadScheduleAssignmentsAsync(
                        db,
                        tenantId.Value,
                        accessibleStaffIds,
                        minDate,
                        maxDate,
                        ct
                    )
                    : [];

            var existingRecords =
                dates.Count > 0
                    ? await HrmsAttendanceDataExchangeHelpers.BatchLoadAttendanceRecordsAsync(
                        db,
                        tenantId.Value,
                        accessibleStaffIds,
                        minDate,
                        maxDate,
                        asNoTracking: true,
                        ct
                    )
                    : [];

            foreach (var r in batch)
            {
                var rowIndex = Math.Max(1, r.RowNumber - 1);
                var empCode = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "EmployeeCode",
                    "employee_code",
                    "emp_code",
                    "staff_code",
                    "code"
                ) ?? string.Empty;
                var rawDate = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "Date",
                    "attendance_date",
                    "punch_date",
                    "work_date"
                );

                if (string.IsNullOrWhiteSpace(empCode) || string.IsNullOrWhiteSpace(rawDate))
                {
                    invalid++;
                    evaluations.Add(
                        InvalidEvaluation(rowIndex, empCode, "Employee code and date are required.")
                    );
                    continue;
                }

                if (!staffMap.TryGetValue(empCode, out var staff))
                {
                    invalid++;
                    evaluations.Add(
                        InvalidEvaluation(
                            rowIndex,
                            empCode,
                            $"No employee found with code '{empCode}'."
                        )
                    );
                    continue;
                }

                if (
                    !HrmsAttendanceDataExchangeHelpers.CanAccessStaffInBatch(
                        staff,
                        isTenantWide,
                        allowedBranchIds
                    )
                )
                {
                    invalid++;
                    evaluations.Add(
                        InvalidEvaluation(
                            rowIndex,
                            empCode,
                            "Operational branch scope denies importing attendance for this employee."
                        )
                    );
                    continue;
                }

                var staffName = staff.DisplayName;
                var encryptedStaffId = idEncryption.Encrypt(staff.Id);

                if (
                    !HrmsAttendanceDataExchangeHelpers.TryParseAttendanceDate(
                        rawDate,
                        defaultTimezone,
                        out var date
                    )
                )
                {
                    invalid++;
                    evaluations.Add(
                        new CsvAttendanceRowEvaluation(
                            rowIndex,
                            empCode,
                            staffName,
                            encryptedStaffId,
                            null,
                            null,
                            null,
                            0,
                            AttendanceStatus.Incomplete,
                            false,
                            false,
                            false,
                            $"Invalid date format '{rawDate}'. Expected YYYY-MM-DD."
                        )
                    );
                    continue;
                }

                if (!seenKeys.Add((staff.Id, date)))
                {
                    duplicates++;
                    evaluations.Add(
                        new CsvAttendanceRowEvaluation(
                            rowIndex,
                            empCode,
                            staffName,
                            encryptedStaffId,
                            date,
                            null,
                            null,
                            0,
                            AttendanceStatus.Incomplete,
                            false,
                            true,
                            false,
                            "Duplicate punch record for this employee and date in the same CSV file."
                        )
                    );
                    continue;
                }

                if (
                    HrmsAttendanceDataExchangeHelpers.FindLockedPayrollPeriodName(
                        date,
                        lockedPeriods
                    ) is
                    { } lockedPeriodName
                )
                {
                    invalid++;
                    evaluations.Add(
                        new CsvAttendanceRowEvaluation(
                            rowIndex,
                            empCode,
                            staffName,
                            encryptedStaffId,
                            date,
                            null,
                            null,
                            0,
                            AttendanceStatus.Incomplete,
                            false,
                            false,
                            false,
                            $"Attendance date {date:yyyy-MM-dd} falls within closed or finalized payroll period '{lockedPeriodName}'."
                        )
                    );
                    continue;
                }

                var rawTz = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "Timezone",
                    "tz",
                    "time_zone",
                    "timezone_id"
                );
                var tzId = !string.IsNullOrWhiteSpace(rawTz) ? rawTz : defaultTimezone;
                if (!HrmsAttendanceDataExchangeHelpers.TryResolveTimeZone(tzId, out var tz))
                {
                    invalid++;
                    evaluations.Add(
                        new CsvAttendanceRowEvaluation(
                            rowIndex,
                            empCode,
                            staffName,
                            encryptedStaffId,
                            date,
                            null,
                            null,
                            0,
                            AttendanceStatus.Incomplete,
                            false,
                            false,
                            false,
                            $"Invalid timezone '{tzId}'."
                        )
                    );
                    continue;
                }

                var shiftCode = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "ShiftCode",
                    "shift_code",
                    "shift",
                    "shift_template_code"
                );
                ShiftTemplate? explicitShift = null;
                if (!string.IsNullOrWhiteSpace(shiftCode))
                {
                    if (
                        !shiftTemplatesByCode.TryGetValue(shiftCode, out explicitShift)
                        || !explicitShift.IsActive
                    )
                    {
                        invalid++;
                        evaluations.Add(
                            new CsvAttendanceRowEvaluation(
                                rowIndex,
                                empCode,
                                staffName,
                                encryptedStaffId,
                                date,
                                null,
                                null,
                                0,
                                AttendanceStatus.Incomplete,
                                false,
                                false,
                                false,
                                $"Shift template '{shiftCode}' was not found or is inactive."
                            )
                        );
                        continue;
                    }
                }

                shiftAssignments.TryGetValue((staff.Id, date), out var shiftAssignment);
                var effectiveShift = HrmsAttendanceDataExchangeHelpers.BuildEffectiveShiftTemplate(
                    explicitShift,
                    shiftAssignment
                );
                var workSchedule = HrmsAttendanceDataExchangeHelpers.ResolveEffectiveWorkSchedule(
                    staff.Id,
                    date,
                    scheduleAssignments
                );

                var rawCheckIn = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "CheckInTime",
                    "CheckIn",
                    "check_in",
                    "check_in_time",
                    "checkin",
                    "clock_in",
                    "in_time"
                );
                var rawCheckOut = HrmsAttendanceDataExchangeHelpers.GetValue(
                    r.Cells,
                    "CheckOutTime",
                    "CheckOut",
                    "check_out",
                    "check_out_time",
                    "checkout",
                    "clock_out",
                    "out_time"
                );

                if (
                    !HrmsAttendanceDataExchangeHelpers.TryNormalizePunchPair(
                        date,
                        rawCheckIn,
                        rawCheckOut,
                        tz,
                        effectiveShift,
                        out var checkInUtc,
                        out var checkOutUtc,
                        out _,
                        out _,
                        out var errMsg
                    )
                )
                {
                    invalid++;
                    evaluations.Add(
                        new CsvAttendanceRowEvaluation(
                            rowIndex,
                            empCode,
                            staffName,
                            encryptedStaffId,
                            date,
                            null,
                            null,
                            0,
                            AttendanceStatus.Incomplete,
                            false,
                            false,
                            false,
                            errMsg
                        )
                    );
                    continue;
                }

                var previewRecord = new AttendanceRecord
                {
                    Date = date,
                    CheckInTime = checkInUtc,
                    CheckOutTime = checkOutUtc,
                    Timezone = tzId,
                };
                AttendancePolicyCalculator.ApplyPolicy(previewRecord, effectiveShift, workSchedule);

                existingRecords.TryGetValue((staff.Id, date), out var existing);
                bool isConflict = existing != null && existing.IsManuallyCorrected;
                if (isConflict)
                    conflicts++;
                else
                    valid++;

                evaluations.Add(
                    new CsvAttendanceRowEvaluation(
                        rowIndex,
                        empCode,
                        staffName,
                        encryptedStaffId,
                        date,
                        checkInUtc,
                        checkOutUtc,
                        previewRecord.TotalWorkedHours,
                        previewRecord.Status,
                        !isConflict,
                        false,
                        isConflict,
                        isConflict
                            ? "Record was manually corrected and is protected from bulk import overwrite."
                            : null
                    )
                );
            }
        }

        return Result<CsvAttendanceImportPreviewResponse>.Success(
            new CsvAttendanceImportPreviewResponse(
                parsedRows.Count,
                valid,
                invalid,
                duplicates,
                conflicts,
                evaluations
            )
        );
    }

    private static CsvAttendanceRowEvaluation InvalidEvaluation(
        int rowIndex,
        string employeeCode,
        string message
    ) =>
        new(
            rowIndex,
            employeeCode,
            null,
            null,
            null,
            null,
            null,
            0,
            AttendanceStatus.Incomplete,
            false,
            false,
            false,
            message
        );
}

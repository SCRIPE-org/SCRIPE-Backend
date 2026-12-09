using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Evaluates attendance CSV rows while hiding/refusing rows for staff outside the caller's branch scope.
/// </summary>
public sealed class PreviewAttendanceCsvImportCommandHandler
    : IRequestHandler<PreviewAttendanceCsvImportCommand, Result<CsvAttendanceImportPreviewResponse>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public PreviewAttendanceCsvImportCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CsvAttendanceImportPreviewResponse>> Handle(
        PreviewAttendanceCsvImportCommand command,
        CancellationToken ct
    )
    {
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var rows = AttendanceCsvParser.ParseCsvLines(command.CsvContent);

        var evaluations = new List<CsvAttendanceRowEvaluation>();
        var seenKeys = new HashSet<string>();

        int valid = 0,
            invalid = 0,
            duplicates = 0,
            conflicts = 0;

        foreach (var r in rows)
        {
            if (string.IsNullOrWhiteSpace(r.EmployeeCode) || string.IsNullOrWhiteSpace(r.Date))
            {
                invalid++;
                evaluations.Add(
                    InvalidEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
                        "Employee code and date are required."
                    )
                );
                continue;
            }

            var staff = await _staffRepo.GetByCodeAsync(r.EmployeeCode.Trim(), tenantId, ct);
            if (staff == null)
            {
                invalid++;
                evaluations.Add(
                    InvalidEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
                        $"No employee found with code '{r.EmployeeCode}'."
                    )
                );
                continue;
            }

            var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
                staff,
                _scopeResolver,
                _currentUser,
                ct,
                "Operational branch scope denies importing attendance for this employee."
            );
            if (accessError is not null)
            {
                invalid++;
                evaluations.Add(InvalidEvaluation(r.RowIndex, r.EmployeeCode, accessError.Message));
                continue;
            }

            var staffName = $"{staff.FirstName} {staff.LastName}".Trim();
            var encryptedStaffId = _idEncryption.Encrypt(staff.Id);

            if (!DateOnly.TryParse(r.Date.Trim(), CultureInfo.InvariantCulture, out var date))
            {
                invalid++;
                evaluations.Add(
                    new CsvAttendanceRowEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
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
                        $"Invalid date format '{r.Date}'. Expected YYYY-MM-DD."
                    )
                );
                continue;
            }

            string fileKey = $"{staff.Id}_{date}";
            if (seenKeys.Contains(fileKey))
            {
                duplicates++;
                evaluations.Add(
                    new CsvAttendanceRowEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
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
            seenKeys.Add(fileKey);

            var checkIn = AttendanceCsvParser.ParseDateTime(
                date,
                r.CheckInTime,
                command.DefaultTimezone
            );
            var checkOut = AttendanceCsvParser.ParseDateTime(
                date,
                r.CheckOutTime,
                command.DefaultTimezone
            );

            if (checkIn.HasValue && checkOut.HasValue && checkOut.Value < checkIn.Value)
            {
                checkOut = checkOut.Value.AddDays(1);
            }

            decimal workedHours = 0;
            var status = AttendanceStatus.Incomplete;
            if (checkIn.HasValue && checkOut.HasValue)
            {
                workedHours = Math.Round((decimal)(checkOut.Value - checkIn.Value).TotalHours, 2);
                status = AttendanceStatus.Present;
            }

            var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(staff.Id, date, ct);
            bool isConflict = existing != null && existing.IsManuallyCorrected;
            if (isConflict)
                conflicts++;
            else
                valid++;

            evaluations.Add(
                new CsvAttendanceRowEvaluation(
                    r.RowIndex,
                    r.EmployeeCode,
                    staffName,
                    encryptedStaffId,
                    date,
                    checkIn,
                    checkOut,
                    workedHours,
                    status,
                    !isConflict,
                    false,
                    isConflict,
                    isConflict
                        ? "Record was manually corrected or previously approved; import will skip unless overwrite requested."
                        : null
                )
            );
        }

        return Result<CsvAttendanceImportPreviewResponse>.Success(
            new CsvAttendanceImportPreviewResponse(
                rows.Count,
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

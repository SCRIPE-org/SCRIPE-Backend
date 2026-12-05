using System.Globalization;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class CreateManualAttendancePunchCommandHandler
    : IRequestHandler<CreateManualAttendancePunchCommand, Result<string>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public CreateManualAttendancePunchCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IStaffMemberRepository staffRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _attendanceRepo = attendanceRepo;
        _staffRepo = staffRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateManualAttendancePunchCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var staffMemberId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        Guid? shiftTemplateId = null;
        if (!string.IsNullOrWhiteSpace(req.ShiftTemplateId))
        {
            shiftTemplateId = _idEncryption.TryDecrypt(req.ShiftTemplateId);
            if (!shiftTemplateId.HasValue || shiftTemplateId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid shift template identifier.");
            }
        }

        var staff = await _staffRepo.GetByIdAsync(staffMemberId.Value, ct);
        if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Staff member not found or does not belong to your tenant."
            );
        }

        if (req.CheckInTime.HasValue && req.CheckOutTime.HasValue)
        {
            var diff = req.CheckOutTime.Value - req.CheckInTime.Value;
            if (diff.TotalHours < 0)
            {
                return Error.Validation(
                    "InvalidTimeRange",
                    "CheckOutTime cannot be earlier than CheckInTime."
                );
            }
        }

        var primarySchedule = await _scheduleAssignmentRepo.GetPrimaryForDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        ShiftTemplate? shift = null;
        if (shiftTemplateId.HasValue)
        {
            shift = await _shiftTemplateRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        }
        WorkSchedule? schedule = null;
        if (primarySchedule != null)
        {
            schedule = await _workScheduleRepo.GetByIdAsync(primarySchedule.WorkScheduleId, ct);
        }

        var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        if (existing != null)
        {
            existing.CheckInTime = req.CheckInTime?.ToUniversalTime();
            existing.CheckOutTime = req.CheckOutTime?.ToUniversalTime();
            existing.Source = AttendanceSource.Manual;
            existing.ShiftTemplateId = shiftTemplateId ?? existing.ShiftTemplateId;
            existing.WorkScheduleId = primarySchedule?.WorkScheduleId ?? existing.WorkScheduleId;
            existing.Timezone = req.Timezone;
            existing.Notes = req.Notes ?? existing.Notes;
            existing.IsManuallyCorrected = true;

            AttendancePolicyCalculator.ApplyPolicy(existing, shift, schedule);

            await _unitOfWork.SaveChangesAsync(ct);
            return Result<string>.Success(_idEncryption.Encrypt(existing.Id));
        }

        var record = new AttendanceRecord
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            Date = req.Date,
            CheckInTime = req.CheckInTime?.ToUniversalTime(),
            CheckOutTime = req.CheckOutTime?.ToUniversalTime(),
            Source = AttendanceSource.Manual,
            WorkScheduleId = primarySchedule?.WorkScheduleId,
            ShiftTemplateId = shiftTemplateId,
            Timezone = req.Timezone,
            Notes = req.Notes,
            IsManuallyCorrected = true,
        };

        AttendancePolicyCalculator.ApplyPolicy(record, shift, schedule);

        await _attendanceRepo.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(record.Id));
    }
}

public sealed class UpdateAttendancePunchCommandHandler
    : IRequestHandler<UpdateAttendancePunchCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateAttendancePunchCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _attendanceRepo = attendanceRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateAttendancePunchCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var record = await _attendanceRepo.GetByIdAsync(id.Value, ct);
        if (record == null || record.TenantId != _currentUser.TenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        record.CheckInTime = command.Request.CheckInTime?.ToUniversalTime();
        record.CheckOutTime = command.Request.CheckOutTime?.ToUniversalTime();

        if (record.CheckInTime.HasValue && record.CheckOutTime.HasValue)
        {
            var diff = record.CheckOutTime.Value - record.CheckInTime.Value;
            if (diff.TotalHours < 0)
            {
                return Error.Validation(
                    "InvalidTimeRange",
                    "CheckOutTime cannot be earlier than CheckInTime."
                );
            }
        }

        if (command.Request.Notes != null)
        {
            record.Notes = command.Request.Notes;
        }

        record.IsManuallyCorrected = true;

        ShiftTemplate? shift = record.ShiftTemplate;
        if (shift == null && record.ShiftTemplateId.HasValue)
        {
            shift = await _shiftTemplateRepo.GetByIdAsync(record.ShiftTemplateId.Value, ct);
        }
        WorkSchedule? schedule = record.WorkSchedule;
        if (schedule == null && record.WorkScheduleId.HasValue)
        {
            schedule = await _workScheduleRepo.GetByIdAsync(record.WorkScheduleId.Value, ct);
        }

        AttendancePolicyCalculator.ApplyPolicy(record, shift, schedule);

        if (command.Request.Status.HasValue)
        {
            record.Status = command.Request.Status.Value;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class PreviewAttendanceCsvImportCommandHandler
    : IRequestHandler<PreviewAttendanceCsvImportCommand, Result<CsvAttendanceImportPreviewResponse>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public PreviewAttendanceCsvImportCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<CsvAttendanceImportPreviewResponse>> Handle(
        PreviewAttendanceCsvImportCommand command,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        var rows = ParseCsvLines(command.CsvContent);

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
                    new CsvAttendanceRowEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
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
                    new CsvAttendanceRowEvaluation(
                        r.RowIndex,
                        r.EmployeeCode,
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
                        $"No employee found with code '{r.EmployeeCode}'."
                    )
                );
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

            DateTimeOffset? checkIn = ParseDateTime(date, r.CheckInTime, command.DefaultTimezone);
            DateTimeOffset? checkOut = ParseDateTime(date, r.CheckOutTime, command.DefaultTimezone);

            // Cross-midnight handling: if check-out time is earlier than check-in time on same date, add 1 day
            if (checkIn.HasValue && checkOut.HasValue && checkOut.Value < checkIn.Value)
            {
                checkOut = checkOut.Value.AddDays(1);
            }

            decimal workedHours = 0;
            var status = AttendanceStatus.Incomplete;

            if (checkIn.HasValue && checkOut.HasValue)
            {
                var diff = checkOut.Value - checkIn.Value;
                workedHours = Math.Round((decimal)diff.TotalHours, 2);
                status = AttendanceStatus.Present;
            }

            // Check if existing record exists in database
            var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(staff.Id, date, ct);
            bool isConflict = existing != null && existing.IsManuallyCorrected;

            if (isConflict)
            {
                conflicts++;
            }
            else
            {
                valid++;
            }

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

    private static List<CsvAttendanceImportRowDto> ParseCsvLines(string csvContent)
    {
        var result = new List<CsvAttendanceImportRowDto>();
        if (string.IsNullOrWhiteSpace(csvContent))
            return result;

        var records = ParseRfc4180Records(csvContent);
        if (records.Count <= 1)
            return result;

        // Skip header row
        for (int i = 1; i < records.Count; i++)
        {
            var parts = records[i];
            if (parts.Count == 0 || parts.All(string.IsNullOrWhiteSpace))
                continue;

            static string SanitizeCell(string? raw)
            {
                var cleaned = CsvFormulaGuard.StripBidiControls(raw);
                return cleaned.Trim();
            }

            var empCode = parts.Count > 0 ? SanitizeCell(parts[0]) : "";
            var date = parts.Count > 1 ? SanitizeCell(parts[1]) : "";
            var checkIn = parts.Count > 2 ? SanitizeCell(parts[2]) : null;
            if (string.IsNullOrEmpty(checkIn))
                checkIn = null;
            var checkOut = parts.Count > 3 ? SanitizeCell(parts[3]) : null;
            if (string.IsNullOrEmpty(checkOut))
                checkOut = null;
            var tz = parts.Count > 4 ? SanitizeCell(parts[4]) : null;
            if (string.IsNullOrEmpty(tz))
                tz = null;
            var key = parts.Count > 5 ? SanitizeCell(parts[5]) : null;
            if (string.IsNullOrEmpty(key))
                key = null;

            result.Add(new CsvAttendanceImportRowDto(i, empCode, date, checkIn, checkOut, tz, key));
        }

        return result;
    }

    /// <summary>
    /// Parses RFC-4180 CSV content supporting quoted fields, embedded commas, escaped quotes (""), and CRLF/LF line endings.
    /// </summary>
    private static List<List<string>> ParseRfc4180Records(string csvContent)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csvContent.Length; i++)
        {
            char c = csvContent[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csvContent.Length && csvContent[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(c);
                }
            }
            else
            {
                if (c == '"' && currentField.Length == 0)
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < csvContent.Length && csvContent[i + 1] == '\n')
                    {
                        i++;
                    }

                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else
                {
                    currentField.Append(c);
                }
            }
        }

        if (currentField.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentField.ToString());
            if (currentRow.Count > 1 || !string.IsNullOrWhiteSpace(currentRow[0]))
            {
                rows.Add(currentRow);
            }
        }

        return rows;
    }

    private static DateTimeOffset? ParseDateTime(
        DateOnly date,
        string? timeStr,
        string defaultTimezone
    )
    {
        if (string.IsNullOrWhiteSpace(timeStr))
            return null;

        if (TimeSpan.TryParse(timeStr, CultureInfo.InvariantCulture, out var ts))
        {
            return new DateTimeOffset(
                date.Year,
                date.Month,
                date.Day,
                ts.Hours,
                ts.Minutes,
                ts.Seconds,
                TimeSpan.Zero
            );
        }

        if (
            DateTimeOffset.TryParse(
                timeStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dto
            )
        )
        {
            return dto.ToUniversalTime();
        }

        return null;
    }
}

public sealed class ImportAttendanceCsvCommandHandler
    : IRequestHandler<ImportAttendanceCsvCommand, Result<CsvAttendanceImportResultResponse>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ImportAttendanceCsvCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<CsvAttendanceImportResultResponse>> Handle(
        ImportAttendanceCsvCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var previewHandler = new PreviewAttendanceCsvImportCommandHandler(
            _staffRepo,
            _attendanceRepo,
            _currentUser,
            _idEncryption
        );
        var previewRes = await previewHandler.Handle(
            new PreviewAttendanceCsvImportCommand(req.CsvContent, req.DefaultTimezone),
            ct
        );

        if (!previewRes.IsSuccess || previewRes.Value == null)
        {
            return Error.Validation("InvalidCsv", "Failed to parse CSV rows.");
        }

        var preview = previewRes.Value;
        int processed = 0,
            created = 0,
            updated = 0,
            skipped = 0;
        var errors = new List<string>();

        foreach (var row in preview.Rows)
        {
            processed++;
            if (!row.IsValid && !row.IsConflict)
            {
                skipped++;
                errors.Add($"Row {row.RowIndex}: {row.ErrorMessage}");
                continue;
            }

            var decryptedStaffId = !string.IsNullOrWhiteSpace(row.StaffMemberId)
                ? _idEncryption.TryDecrypt(row.StaffMemberId)
                : null;
            if (
                !decryptedStaffId.HasValue
                || decryptedStaffId.Value == Guid.Empty
                || !row.Date.HasValue
            )
            {
                skipped++;
                continue;
            }

            var staffId = decryptedStaffId.Value;
            var primarySchedule = await _scheduleAssignmentRepo.GetPrimaryForDateAsync(
                staffId,
                row.Date.Value,
                ct
            );
            WorkSchedule? schedule = null;
            if (primarySchedule != null)
            {
                schedule = await _workScheduleRepo.GetByIdAsync(primarySchedule.WorkScheduleId, ct);
            }

            var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(
                staffId,
                row.Date.Value,
                ct
            );
            if (existing != null)
            {
                if (existing.IsManuallyCorrected && !req.OverwriteExistingNonCorrected)
                {
                    skipped++;
                    continue;
                }

                existing.CheckInTime = row.CheckInTime;
                existing.CheckOutTime = row.CheckOutTime;
                existing.Source = AttendanceSource.Import;
                existing.Timezone = req.DefaultTimezone;

                AttendancePolicyCalculator.ApplyPolicy(existing, null, schedule);

                updated++;
            }
            else
            {
                var record = new AttendanceRecord
                {
                    TenantId = tenantId,
                    StaffMemberId = staffId,
                    Date = row.Date.Value,
                    CheckInTime = row.CheckInTime,
                    CheckOutTime = row.CheckOutTime,
                    Source = AttendanceSource.Import,
                    WorkScheduleId = primarySchedule?.WorkScheduleId,
                    Timezone = req.DefaultTimezone,
                    IsManuallyCorrected = false,
                };

                AttendancePolicyCalculator.ApplyPolicy(record, null, schedule);

                await _attendanceRepo.AddAsync(record, ct);
                created++;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result<CsvAttendanceImportResultResponse>.Success(
            new CsvAttendanceImportResultResponse(processed, created, updated, skipped, errors)
        );
    }
}

// ── Sprint 3: Handlers ──

public sealed class SubmitAttendanceCorrectionCommandHandler
    : IRequestHandler<SubmitAttendanceCorrectionCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public SubmitAttendanceCorrectionCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _attendanceRepo = attendanceRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(
        SubmitAttendanceCorrectionCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return Error.Validation(
                "ReasonRequired",
                "A reason for attendance correction is strictly required for audit trace."
            );
        }

        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var record = await _attendanceRepo.GetByIdWithDetailsAsync(id.Value, ct);
        if (record == null || record.TenantId != _currentUser.TenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var prevCheckIn = record.CheckInTime;
        var prevCheckOut = record.CheckOutTime;
        var prevWorkedHours = record.TotalWorkedHours;

        var newCheckIn = req.NewCheckInTime?.ToUniversalTime();
        var newCheckOut = req.NewCheckOutTime?.ToUniversalTime();

        record.CheckInTime = newCheckIn;
        record.CheckOutTime = newCheckOut;
        record.IsManuallyCorrected = true;

        // Resolve Shift or WorkSchedule for accurate policy recalculation
        ShiftTemplate? shift = record.ShiftTemplate;
        if (shift == null && record.ShiftTemplateId.HasValue)
        {
            shift = await _shiftTemplateRepo.GetByIdAsync(record.ShiftTemplateId.Value, ct);
        }
        WorkSchedule? schedule = record.WorkSchedule;
        if (schedule == null && record.WorkScheduleId.HasValue)
        {
            schedule = await _workScheduleRepo.GetByIdAsync(record.WorkScheduleId.Value, ct);
        }

        AttendancePolicyCalculator.ApplyPolicy(record, shift, schedule);

        var correction = new AttendanceRecordCorrection
        {
            TenantId = _currentUser.TenantId,
            AttendanceRecordId = record.Id,
            PreviousCheckInTime = prevCheckIn?.ToUniversalTime(),
            PreviousCheckOutTime = prevCheckOut?.ToUniversalTime(),
            NewCheckInTime = newCheckIn,
            NewCheckOutTime = newCheckOut,
            PreviousWorkedHours = prevWorkedHours,
            NewWorkedHours = record.TotalWorkedHours,
            Reason = req.Reason.Trim(),
            CorrectedByUserId = _currentUser.Id,
            CorrectedByUserName = _currentUser.Username,
        };

        record.Corrections.Add(correction);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class ApproveOvertimeCommandHandler : IRequestHandler<ApproveOvertimeCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ApproveOvertimeCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _attendanceRepo = attendanceRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(ApproveOvertimeCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var record = await _attendanceRepo.GetByIdAsync(id.Value, ct);
        if (record == null || record.TenantId != _currentUser.TenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        if (command.Request.ApprovedMinutes < 0)
        {
            return Error.Validation(
                "InvalidMinutes",
                "Approved overtime minutes cannot be negative."
            );
        }

        if (command.Request.ApprovedMinutes > record.RecordedOvertimeMinutes)
        {
            return Error.Validation(
                "ExceedsRecorded",
                $"Approved overtime ({command.Request.ApprovedMinutes}m) cannot exceed recorded overtime ({record.RecordedOvertimeMinutes}m)."
            );
        }

        record.ApprovedOvertimeMinutes = command.Request.ApprovedMinutes;
        record.IsOvertimeApproved = true;
        record.OvertimeApprovedByUserId = _currentUser.Id;
        record.OvertimeApprovedAt = DateTimeOffset.UtcNow;
        record.OvertimeApprovalNotes = command.Request.Notes?.Trim();

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class ConfirmAbsenceCommandHandler
    : IRequestHandler<ConfirmAbsenceCommand, Result<string>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ConfirmAbsenceCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IStaffShiftAssignmentRepository shiftAssignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftAssignmentRepo = shiftAssignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(ConfirmAbsenceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return Error.Validation("ReasonRequired", "Reason is required to confirm absence.");
        }

        var staffMemberId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var staff = await _staffRepo.GetByIdAsync(staffMemberId.Value, ct);
        if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Staff member not found or does not belong to your tenant."
            );
        }

        // Validate scheduled workday: must be a defined scheduled workday per master prompt
        var shift = await _shiftAssignmentRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        var primarySchedule = await _scheduleAssignmentRepo.GetPrimaryForDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );

        bool isScheduled = false;
        if (shift != null)
        {
            isScheduled = true;
        }
        else if (primarySchedule?.WorkSchedule?.Days != null)
        {
            var dayConfig = primarySchedule.WorkSchedule.Days.FirstOrDefault(d =>
                d.DayOfWeek == req.Date.DayOfWeek
            );
            if (dayConfig != null && dayConfig.IsWorkingDay)
            {
                isScheduled = true;
            }
        }

        if (!isScheduled)
        {
            return Error.Validation(
                "NotScheduledWorkday",
                "Cannot confirm absence on a day that is not a defined scheduled workday or shift."
            );
        }

        var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        if (existing != null)
        {
            existing.IsConfirmedAbsence = true;
            existing.ConfirmedAbsenceReason = req.Reason.Trim();
            existing.ConfirmedAbsenceByUserId = _currentUser.Id;
            existing.ConfirmedAbsenceAt = DateTimeOffset.UtcNow;
            existing.Status = AttendanceStatus.Absent;
            existing.TotalWorkedHours = 0;
            existing.LateMinutes = 0;
            existing.EarlyDepartureMinutes = 0;
            existing.IsLateWithinGrace = false;
            existing.IsLateExceedingGrace = false;
            existing.IsEarlyDepartureWithinGrace = false;
            existing.IsEarlyDepartureExceedingGrace = false;
            existing.RecordedOvertimeMinutes = 0;
            existing.IsManuallyCorrected = true;

            await _unitOfWork.SaveChangesAsync(ct);
            return Result<string>.Success(_idEncryption.Encrypt(existing.Id));
        }

        var record = new AttendanceRecord
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            Date = req.Date,
            TotalWorkedHours = 0,
            Status = AttendanceStatus.Absent,
            Source = AttendanceSource.Manual,
            WorkScheduleId = primarySchedule?.WorkScheduleId,
            ShiftTemplateId = shift?.ShiftTemplateId,
            IsConfirmedAbsence = true,
            ConfirmedAbsenceReason = req.Reason.Trim(),
            ConfirmedAbsenceByUserId = _currentUser.Id,
            ConfirmedAbsenceAt = DateTimeOffset.UtcNow,
            IsManuallyCorrected = true,
        };

        await _attendanceRepo.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(record.Id));
    }
}

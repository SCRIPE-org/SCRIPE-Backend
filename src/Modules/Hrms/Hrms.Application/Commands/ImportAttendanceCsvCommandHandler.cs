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
/// Imports attendance records evaluated by <see cref="PreviewAttendanceCsvImportCommandHandler"/>,
/// ensuring branch-unauthorized staff rows cannot be imported.
/// </summary>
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
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ImportAttendanceCsvCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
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
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CsvAttendanceImportResultResponse>> Handle(
        ImportAttendanceCsvCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);

        var previewHandler = new PreviewAttendanceCsvImportCommandHandler(
            _staffRepo,
            _attendanceRepo,
            _currentUser,
            _idEncryption,
            _scopeResolver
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

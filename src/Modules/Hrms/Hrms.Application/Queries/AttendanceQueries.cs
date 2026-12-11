using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public record GetAttendanceRecordsQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null,
    string? StaffMemberId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<List<AttendanceRecordListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public record GetAttendanceRecordByIdQuery(string Id)
    : IQuery<Result<AttendanceRecordResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

// ── Sprint 3: Queries ──

public record GetAttendanceCorrectionsQuery(
    string AttendanceRecordId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<List<AttendanceCorrectionHistoryDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public record GetPeriodAttendanceSummaryQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null,
    string? StaffMemberId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PeriodAttendanceReportResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public record PreviewHrmsAttendanceBatchQuery(string CsvContent, string DefaultTimezone = "UTC")
    : IQuery<Result<CsvAttendanceImportPreviewResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

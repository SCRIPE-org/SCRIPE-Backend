using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

public record CreateManualAttendancePunchCommand(CreateManualAttendancePunchRequest Request) : ICommand<Guid>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record UpdateAttendancePunchCommand(Guid Id, UpdateAttendancePunchRequest Request) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record PreviewAttendanceCsvImportCommand(string CsvContent, string DefaultTimezone = "UTC") : ICommand<CsvAttendanceImportPreviewResponse>;

public record ImportAttendanceCsvCommand(ImportAttendanceCsvRequest Request) : ICommand<CsvAttendanceImportResultResponse>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

// ── Sprint 3: Attendance Policies, Corrections & Reporting Commands ──

public record SubmitAttendanceCorrectionCommand(Guid Id, SubmitAttendanceCorrectionRequest Request) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record ApproveOvertimeCommand(Guid Id, ApproveOvertimeRequest Request) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record ConfirmAbsenceCommand(ConfirmAbsenceRequest Request) : ICommand<Guid>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

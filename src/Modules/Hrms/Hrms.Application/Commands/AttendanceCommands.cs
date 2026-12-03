using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

public record CreateManualAttendancePunchCommand(CreateManualAttendancePunchRequest Request)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record UpdateAttendancePunchCommand(string Id, UpdateAttendancePunchRequest Request)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

[NaturallyIdempotent(
    "Read-only CSV import validation preview without persistent database state mutation."
)]
public record PreviewAttendanceCsvImportCommand(string CsvContent, string DefaultTimezone = "UTC")
    : ICommand<CsvAttendanceImportPreviewResponse>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public record ImportAttendanceCsvCommand(ImportAttendanceCsvRequest Request)
    : ICommand<CsvAttendanceImportResultResponse>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

// ── Sprint 3: Attendance Policies, Corrections & Reporting Commands ──

public record SubmitAttendanceCorrectionCommand(
    string Id,
    SubmitAttendanceCorrectionRequest Request
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record ApproveOvertimeCommand(string Id, ApproveOvertimeRequest Request)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

public record ConfirmAbsenceCommand(ConfirmAbsenceRequest Request)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Attendance:"];
}

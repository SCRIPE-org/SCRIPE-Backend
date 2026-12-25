using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Application.Commands;

/// <summary>Outcome of running OWASP upload inspection and dry-run checks on legacy attendance CSV text.</summary>
public sealed record AttendanceCsvDryRunResult(bool HasRowsToPreview);

/// <summary>Outcome of executing legacy attendance CSV import through <see cref="IDataExchangeOrchestrator"/>.</summary>
public sealed record AttendanceCsvImportOutcome(
    int ProcessedCount,
    int CreatedCount,
    int UpdatedCount,
    int SkippedCount,
    List<string> Errors
);

/// <summary>Runs upload inspection and DataTransfer dry-run validation for attendance CSV content.</summary>
[NaturallyIdempotent(
    "Read-only dry-run attendance CSV validation; performs no database mutations."
)]
public sealed record RunAttendanceCsvDryRunCommand(
    string CsvContent,
    string DefaultTimezone = "UTC",
    bool OverwriteExistingNonCorrected = false
) : ICommand<AttendanceCsvDryRunResult>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "DataTransfer.Import";
}

/// <summary>Executes attendance CSV import through <see cref="IDataExchangeOrchestrator"/> and collects row errors.</summary>
public sealed record ExecuteAttendanceCsvImportCommand(
    string CsvContent,
    string DefaultTimezone = "UTC",
    bool OverwriteExistingNonCorrected = false,
    string? IdempotencyKey = null
) : ICommand<AttendanceCsvImportOutcome>, IRequireFeature, IIdempotentCommand
{
    /// <inheritdoc />
    public string RequiredFeatureName => "DataTransfer.Import";

    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    /// <inheritdoc />
    bool IIdempotentCommand.BypassBusinessTransaction => true;
}

internal static class AttendanceCsvAutoMappingHelper
{
    public static List<DataExchangeColumnMapping> BuildAutoMappings(
        DataExchangeInspectedSheetDto sheet
    ) =>
        sheet
            .SuggestedMappings.Where(m =>
                !m.IsDiagnosticColumn && !string.IsNullOrWhiteSpace(m.TargetFieldKey)
            )
            .Select(m => new DataExchangeColumnMapping(m.SourceColumnHeader, m.TargetFieldKey!))
            .ToList();
}

/// <summary>Handles <see cref="RunAttendanceCsvDryRunCommand"/>.</summary>
public sealed class RunAttendanceCsvDryRunCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<RunAttendanceCsvDryRunCommand, Result<AttendanceCsvDryRunResult>>
{
    /// <inheritdoc />
    public async Task<Result<AttendanceCsvDryRunResult>> Handle(
        RunAttendanceCsvDryRunCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.CsvContent))
            return Result.Success(new AttendanceCsvDryRunResult(false));

        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(request.CsvContent));
        var inspect = await orchestrator.InspectUploadAsync(
            "hrms.attendance",
            ms,
            "attendance-preview.csv",
            multiSheet: false,
            ct
        );
        if (inspect.IsFailure)
        {
            return inspect.Error.Code == "DataTransfer.EmptyFile"
                ? Result.Success(new AttendanceCsvDryRunResult(false))
                : Result.Failure<AttendanceCsvDryRunResult>(inspect.Error);
        }

        var sheet = inspect.Value.Sheets.FirstOrDefault();
        if (sheet is null || sheet.IsEmpty || sheet.EstimatedRowCount == 0)
            return Result.Success(new AttendanceCsvDryRunResult(false));

        var mappings = AttendanceCsvAutoMappingHelper.BuildAutoMappings(sheet);
        if (mappings.Count > 0)
        {
            var dryRun = await orchestrator.DryRunAsync(
                new DataExchangeDryRunRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "csv",
                    EntityKey: "hrms.attendance",
                    IsMultiSheet: false,
                    Mode: request.OverwriteExistingNonCorrected
                        ? DataExchangeImportMode.Upsert
                        : DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: request.DefaultTimezone,
                    Mappings: mappings,
                    SheetMappings: null
                ),
                ct
            );
            if (dryRun.IsFailure)
                return Result.Failure<AttendanceCsvDryRunResult>(dryRun.Error);
        }

        return Result.Success(new AttendanceCsvDryRunResult(true));
    }
}

/// <summary>Handles <see cref="ExecuteAttendanceCsvImportCommand"/>.</summary>
public sealed class ExecuteAttendanceCsvImportCommandHandler(
    IDataExchangeOrchestrator orchestrator,
    ISpreadsheetStreamEngine? streamEngine = null
) : IRequestHandler<ExecuteAttendanceCsvImportCommand, Result<AttendanceCsvImportOutcome>>
{
    /// <inheritdoc />
    public async Task<Result<AttendanceCsvImportOutcome>> Handle(
        ExecuteAttendanceCsvImportCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.CsvContent))
            return Result.Success(new AttendanceCsvImportOutcome(0, 0, 0, 0, []));

        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(request.CsvContent));
        var inspect = await orchestrator.InspectUploadAsync(
            "hrms.attendance",
            ms,
            "attendance-import.csv",
            multiSheet: false,
            ct
        );
        if (inspect.IsFailure)
        {
            return inspect.Error.Code == "DataTransfer.EmptyFile"
                ? Result.Success(new AttendanceCsvImportOutcome(0, 0, 0, 0, []))
                : Result.Failure<AttendanceCsvImportOutcome>(inspect.Error);
        }

        var sheet = inspect.Value.Sheets.FirstOrDefault();
        if (sheet is null || sheet.IsEmpty || sheet.EstimatedRowCount == 0)
            return Result.Success(new AttendanceCsvImportOutcome(0, 0, 0, 0, []));

        var mappings = AttendanceCsvAutoMappingHelper.BuildAutoMappings(sheet);
        var execRes = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "csv",
                OriginalFileName: "attendance-import.csv",
                EntityKey: "hrms.attendance",
                IsMultiSheet: false,
                Mode: request.OverwriteExistingNonCorrected
                    ? DataExchangeImportMode.Upsert
                    : DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: request.DefaultTimezone,
                Mappings: mappings,
                SheetMappings: null,
                RunInBackground: false
            ),
            ct
        );
        if (execRes.IsFailure)
            return Result.Failure<AttendanceCsvImportOutcome>(execRes.Error);

        var exec = execRes.Value;
        var errors = await ExtractRejectedRowErrorsAsync(exec, ct);

        return Result.Success(
            new AttendanceCsvImportOutcome(
                ProcessedCount: exec.TotalRows,
                CreatedCount: exec.CreatedRows,
                UpdatedCount: exec.UpdatedRows,
                SkippedCount: exec.RejectedRows,
                Errors: errors
            )
        );
    }

    private async Task<List<string>> ExtractRejectedRowErrorsAsync(
        DataExchangeExecuteImportResponseDto exec,
        CancellationToken ct
    )
    {
        var errors = new List<string>();
        if (exec.RejectedRows <= 0)
            return errors;

        if (exec.HasRejectedWorkbook && streamEngine is not null)
        {
            var artifact = await orchestrator.DownloadArtifactAsync(exec.JobId, "rejected", ct);
            if (artifact.IsSuccess)
            {
                await using var rawStream = artifact.Value.Content;
                Stream streamToRead = rawStream;
                MemoryStream? buffered = null;
                try
                {
                    if (!rawStream.CanSeek)
                    {
                        buffered = new MemoryStream();
                        await rawStream.CopyToAsync(buffered, ct);
                        buffered.Position = 0;
                        streamToRead = buffered;
                    }
                    await foreach (
                        var row in streamEngine.ReadRowsAsync(
                            streamToRead,
                            artifact.Value.FileName,
                            null,
                            ct
                        )
                    )
                    {
                        row.Cells.TryGetValue("_RowNumber", out var rowNum);
                        row.Cells.TryGetValue("_ErrorMessage", out var msg);
                        var displayRow = !string.IsNullOrWhiteSpace(rowNum)
                            ? rowNum
                            : row.RowNumber.ToString();
                        if (!string.IsNullOrWhiteSpace(msg))
                            errors.Add($"Row {displayRow}: {msg}");
                    }
                }
                finally
                {
                    if (buffered is not null)
                        await buffered.DisposeAsync();
                }
            }
        }

        if (errors.Count == 0 && !string.IsNullOrWhiteSpace(exec.ErrorSummary))
            errors.Add(exec.ErrorSummary);

        return errors;
    }
}

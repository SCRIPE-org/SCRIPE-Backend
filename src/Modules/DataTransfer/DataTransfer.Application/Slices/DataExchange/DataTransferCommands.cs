using System.Security.Cryptography;
using System.Text.Json.Serialization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Application.Commands;

/// <summary>
/// Performs OWASP pre-flight inspection on an uploaded workbook, stages the sanitized stream,
/// and returns inferred headers, sample rows, and deterministic mapping suggestions.
/// </summary>
public sealed record InspectDataExchangeUploadCommand(
    string EntityKey,
    [property: JsonIgnore] Stream FileStream,
    string FileName,
    bool MultiSheet = false,
    string? IdempotencyKey = null
)
    : ICommand<DataExchangeInspectResponseDto>,
        IIdempotentCommand,
        ICustomIdempotencyFingerprint,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Import";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    bool IIdempotentCommand.BypassBusinessTransaction => true;

    public string ComputePayloadHash()
    {
        string fileSha256;
        if (FileStream is { CanSeek: true })
        {
            var originalPosition = FileStream.Position;
            FileStream.Position = 0;
            using var sha = SHA256.Create();
            var hashBytes = sha.ComputeHash(FileStream);
            FileStream.Position = originalPosition;
            fileSha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        else
        {
            fileSha256 = "unseekable";
        }

        return IdempotencyFingerprint.ComputeFromFields(
            EntityKey.Trim().ToLowerInvariant(),
            FileName.Trim(),
            MultiSheet,
            fileSha256
        );
    }
}

/// <summary>
/// Handles <see cref="InspectDataExchangeUploadCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class InspectDataExchangeUploadCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<InspectDataExchangeUploadCommand, Result<DataExchangeInspectResponseDto>>
{
    public Task<Result<DataExchangeInspectResponseDto>> Handle(
        InspectDataExchangeUploadCommand request,
        CancellationToken cancellationToken
    ) =>
        orchestrator.InspectUploadAsync(
            request.EntityKey,
            request.FileStream,
            request.FileName,
            request.MultiSheet,
            cancellationToken
        );
}

/// <summary>
/// Executes a single-entity or multi-sheet topological import with hard quota reservation,
/// 250-row partial-commit chunking, rejected workbook generation, and optional ephemeral onboarding.
/// Marked with <see cref="IContainsSecretsInResponse"/> so ephemeral one-time passwords are never cached.
/// </summary>
public sealed record ExecuteDataExchangeImportCommand(
    DataExchangeExecuteImportRequestDto Request,
    string? IdempotencyKey = null
)
    : ICommand<DataExchangeExecuteImportResponseDto>,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Import";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="ExecuteDataExchangeImportCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class ExecuteDataExchangeImportCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<
        ExecuteDataExchangeImportCommand,
        Result<DataExchangeExecuteImportResponseDto>
    >
{
    public Task<Result<DataExchangeExecuteImportResponseDto>> Handle(
        ExecuteDataExchangeImportCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.ExecuteImportAsync(request.Request, cancellationToken);
}

/// <summary>
/// Executes a formula-neutralized, FLS-redacted, tenant-scoped streaming export and records an audit job.
/// </summary>
public sealed record ExecuteDataExchangeExportCommand(
    DataExchangeExportRequestDto Request,
    string? IdempotencyKey = null
) : ICommand<DataExchangeBinaryFile>, IIdempotentCommand, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Export";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    bool IIdempotentCommand.BypassBusinessTransaction => true;

    // Binary export files contain tenant PII/records — never cache responses in shared idempotency store.
    bool IIdempotentCommand.IsResponseCacheable => false;
}

/// <summary>
/// Handles <see cref="ExecuteDataExchangeExportCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class ExecuteDataExchangeExportCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<ExecuteDataExchangeExportCommand, Result<DataExchangeBinaryFile>>
{
    public Task<Result<DataExchangeBinaryFile>> Handle(
        ExecuteDataExchangeExportCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.ExecuteExportAsync(request.Request, cancellationToken);
}

/// <summary>
/// Enqueues an asynchronous formula-safe export job rendered to blob storage for background download.
/// </summary>
public sealed record EnqueueDataExchangeExportCommand(
    DataExchangeExportRequestDto Request,
    string? IdempotencyKey = null
) : ICommand<DataTransferJobDto>, IIdempotentCommand, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Export";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="EnqueueDataExchangeExportCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class EnqueueDataExchangeExportCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<EnqueueDataExchangeExportCommand, Result<DataTransferJobDto>>
{
    public Task<Result<DataTransferJobDto>> Handle(
        EnqueueDataExchangeExportCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.EnqueueExportAsync(request.Request, cancellationToken);
}

/// <summary>
/// Requests cancellation of a queued or actively running Data Exchange job, releasing unused quota holds.
/// </summary>
public sealed record CancelDataTransferJobCommand(Guid JobId, string? IdempotencyKey = null)
    : ICommand<DataTransferJobDto>,
        IIdempotentCommand,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="CancelDataTransferJobCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class CancelDataTransferJobCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<CancelDataTransferJobCommand, Result<DataTransferJobDto>>
{
    public Task<Result<DataTransferJobDto>> Handle(
        CancelDataTransferJobCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.CancelJobAsync(request.JobId, cancellationToken);
}

/// <summary>
/// Creates or updates a tenant-scoped saved column-mapping preset.
/// </summary>
public sealed record SaveDataExchangePresetCommand(
    SaveMappingPresetRequestDto Request,
    string? IdempotencyKey = null
) : ICommand<DataExchangeSavedPresetDto>, IIdempotentCommand, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="SaveDataExchangePresetCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class SaveDataExchangePresetCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<SaveDataExchangePresetCommand, Result<DataExchangeSavedPresetDto>>
{
    public Task<Result<DataExchangeSavedPresetDto>> Handle(
        SaveDataExchangePresetCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.SavePresetAsync(request.Request, cancellationToken);
}

/// <summary>
/// Marks a tenant-scoped saved column-mapping preset as the default preset for its entity.
/// </summary>
public sealed record SetDefaultDataExchangePresetCommand(
    Guid PresetId,
    string? IdempotencyKey = null
) : ICommand<DataExchangeSavedPresetDto>, IIdempotentCommand, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="SetDefaultDataExchangePresetCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class SetDefaultDataExchangePresetCommandHandler(
    IDataExchangeOrchestrator orchestrator
) : IRequestHandler<SetDefaultDataExchangePresetCommand, Result<DataExchangeSavedPresetDto>>
{
    public Task<Result<DataExchangeSavedPresetDto>> Handle(
        SetDefaultDataExchangePresetCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.SetDefaultPresetAsync(request.PresetId, cancellationToken);
}

/// <summary>
/// Soft-deletes a tenant-scoped saved column-mapping preset.
/// </summary>
public sealed record DeleteDataExchangePresetCommand(Guid PresetId, string? IdempotencyKey = null)
    : ICommand,
        IIdempotentCommand,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";

    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
}

/// <summary>
/// Handles <see cref="DeleteDataExchangePresetCommand"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class DeleteDataExchangePresetCommandHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<DeleteDataExchangePresetCommand, Result>
{
    public Task<Result> Handle(
        DeleteDataExchangePresetCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.DeletePresetAsync(request.PresetId, cancellationToken);
}

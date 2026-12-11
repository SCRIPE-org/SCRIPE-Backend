using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Application.Commands;

/// <summary>
/// Generates a tenant-scoped branded report synchronously (when within sync thresholds)
/// or enqueues an asynchronous background report job. Binary/PII responses are never cached
/// in the shared idempotency store (<see cref="IsResponseCacheable"/> is <see langword="false"/>).
/// </summary>
public sealed record GenerateReportCommand(
    GenerateReportRequestDto Request,
    string? IdempotencyKey = null
) : ICommand<GenerateReportResultDto>, IIdempotentCommand, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "DataTransfer.Export";

    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    bool IIdempotentCommand.BypassBusinessTransaction => true;

    // Report binaries contain tenant PII/operational metrics — never cache in shared idempotency store.
    bool IIdempotentCommand.IsResponseCacheable => false;
}

/// <summary>
/// Handles <see cref="GenerateReportCommand"/> via <see cref="IReportOrchestrator"/>.
/// </summary>
public sealed class GenerateReportCommandHandler(IReportOrchestrator orchestrator)
    : IRequestHandler<GenerateReportCommand, Result<GenerateReportResultDto>>
{
    /// <inheritdoc />
    public Task<Result<GenerateReportResultDto>> Handle(
        GenerateReportCommand request,
        CancellationToken cancellationToken
    ) => orchestrator.GenerateReportAsync(request.Request, cancellationToken);
}

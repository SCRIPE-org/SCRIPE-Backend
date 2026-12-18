using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Application.Queries;

/// <summary>
/// Lists all registered Data Exchange entities visible to the current tenant and caller permissions.
/// </summary>
/// <param name="IncludeQuotas">When <c>false</c>, omits quota limit and remaining-slot lookups during lightweight mount discovery.</param>
public sealed record ListDataExchangeEntitiesQuery(bool IncludeQuotas = true)
    : IQuery<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="ListDataExchangeEntitiesQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class ListDataExchangeEntitiesQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<
        ListDataExchangeEntitiesQuery,
        Result<IReadOnlyList<DataExchangeEntitySummaryDto>>
    >
{
    public Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> Handle(
        ListDataExchangeEntitiesQuery request,
        CancellationToken cancellationToken
    ) =>
        request.IncludeQuotas
            ? orchestrator.ListEntitiesAsync(cancellationToken)
            : orchestrator.ListEntitiesAsync(includeQuotas: false, cancellationToken);
}

/// <summary>
/// Retrieves the effective column descriptor, custom fields, FLS restrictions, and quota snapshot for an entity.
/// </summary>
public sealed record GetDataExchangeDescriptorQuery(string EntityKey)
    : IQuery<Result<DataExchangeDescriptorResponseDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="GetDataExchangeDescriptorQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class GetDataExchangeDescriptorQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<GetDataExchangeDescriptorQuery, Result<DataExchangeDescriptorResponseDto>>
{
    public Task<Result<DataExchangeDescriptorResponseDto>> Handle(
        GetDataExchangeDescriptorQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.GetEntityDescriptorAsync(request.EntityKey, cancellationToken);
}

/// <summary>
/// Generates a single-entity or multi-sheet smart template workbook (.xlsx, .csv, or .tsv).
/// </summary>
public sealed record GenerateDataExchangeTemplateQuery(
    string EntityKey,
    string Format = "xlsx",
    string Locale = "en",
    bool MultiSheet = false,
    IReadOnlyList<string>? EntityKeys = null
) : IQuery<Result<DataExchangeBinaryFile>>, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="GenerateDataExchangeTemplateQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class GenerateDataExchangeTemplateQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<GenerateDataExchangeTemplateQuery, Result<DataExchangeBinaryFile>>
{
    public Task<Result<DataExchangeBinaryFile>> Handle(
        GenerateDataExchangeTemplateQuery request,
        CancellationToken cancellationToken
    ) =>
        orchestrator.GenerateTemplateAsync(
            request.EntityKey,
            request.Format,
            request.Locale,
            request.MultiSheet,
            request.EntityKeys,
            cancellationToken
        );
}

/// <summary>
/// Executes a non-mutating pre-flight validation and hard quota simulation against a staged upload.
/// </summary>
public sealed record DryRunDataExchangeQuery(DataExchangeDryRunRequestDto Request)
    : IQuery<Result<DataExchangeDryRunResponseDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Import";
}

/// <summary>
/// Handles <see cref="DryRunDataExchangeQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class DryRunDataExchangeQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<DryRunDataExchangeQuery, Result<DataExchangeDryRunResponseDto>>
{
    public Task<Result<DataExchangeDryRunResponseDto>> Handle(
        DryRunDataExchangeQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.DryRunAsync(request.Request, cancellationToken);
}

/// <summary>
/// Lists saved column-mapping presets for the current tenant, optionally filtered by entity key or search term.
/// </summary>
public sealed record ListDataExchangePresetsQuery(string? EntityKey = null, string? Search = null)
    : IQuery<Result<IReadOnlyList<DataExchangeSavedPresetDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="ListDataExchangePresetsQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class ListDataExchangePresetsQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<
        ListDataExchangePresetsQuery,
        Result<IReadOnlyList<DataExchangeSavedPresetDto>>
    >
{
    public Task<Result<IReadOnlyList<DataExchangeSavedPresetDto>>> Handle(
        ListDataExchangePresetsQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.ListPresetsAsync(request.EntityKey, request.Search, cancellationToken);
}

/// <summary>
/// Lists paginated Data Transfer job history for the current tenant with optional entity, search, and status filters.
/// </summary>
public sealed record ListDataTransferJobsQuery(
    int Page = 1,
    int PageSize = 20,
    string? EntityKey = null,
    string? Search = null,
    DataTransferJobStatus? Status = null
) : IQuery<Result<PagedResult<DataTransferJobDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="ListDataTransferJobsQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class ListDataTransferJobsQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<ListDataTransferJobsQuery, Result<PagedResult<DataTransferJobDto>>>
{
    public Task<Result<PagedResult<DataTransferJobDto>>> Handle(
        ListDataTransferJobsQuery request,
        CancellationToken cancellationToken
    ) =>
        orchestrator.ListJobsAsync(
            Math.Max(1, request.Page),
            Math.Clamp(request.PageSize, 1, 100),
            request.EntityKey,
            request.Search,
            request.Status,
            cancellationToken
        );
}

/// <summary>
/// Retrieves a single Data Transfer job by identifier within the caller's tenant scope.
/// </summary>
public sealed record GetDataTransferJobQuery(Guid JobId)
    : IQuery<Result<DataTransferJobDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="GetDataTransferJobQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class GetDataTransferJobQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<GetDataTransferJobQuery, Result<DataTransferJobDto>>
{
    public Task<Result<DataTransferJobDto>> Handle(
        GetDataTransferJobQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.GetJobAsync(request.JobId, cancellationToken);
}

/// <summary>
/// Streams a generated export or rejected-rows workbook artifact for a completed job.
/// </summary>
public sealed record DownloadDataExchangeArtifactQuery(Guid JobId, string ArtifactKind)
    : IQuery<Result<DataExchangeStreamFile>>,
        IRequireFeature
{
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="DownloadDataExchangeArtifactQuery"/> via <see cref="IDataExchangeOrchestrator"/>.
/// </summary>
public sealed class DownloadDataExchangeArtifactQueryHandler(IDataExchangeOrchestrator orchestrator)
    : IRequestHandler<DownloadDataExchangeArtifactQuery, Result<DataExchangeStreamFile>>
{
    public Task<Result<DataExchangeStreamFile>> Handle(
        DownloadDataExchangeArtifactQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.DownloadArtifactAsync(request.JobId, request.ArtifactKind, cancellationToken);
}

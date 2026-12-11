using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Application.Queries;

/// <summary>
/// Lists all registered report definitions visible to the current tenant and caller permissions.
/// </summary>
public sealed record GetReportCatalogQuery
    : IQuery<Result<IReadOnlyList<ReportCatalogItemDto>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="GetReportCatalogQuery"/> via <see cref="IReportOrchestrator"/>.
/// </summary>
public sealed class GetReportCatalogQueryHandler(IReportOrchestrator orchestrator)
    : IRequestHandler<GetReportCatalogQuery, Result<IReadOnlyList<ReportCatalogItemDto>>>
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ReportCatalogItemDto>>> Handle(
        GetReportCatalogQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.GetCatalogAsync(cancellationToken);
}

/// <summary>
/// Streams a generated report artifact for a completed asynchronous report job.
/// </summary>
public sealed record DownloadReportJobQuery(Guid JobId)
    : IQuery<Result<DataExchangeStreamFile>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "DataTransfer.Access";
}

/// <summary>
/// Handles <see cref="DownloadReportJobQuery"/> via <see cref="IReportOrchestrator"/>.
/// </summary>
public sealed class DownloadReportJobQueryHandler(IReportOrchestrator orchestrator)
    : IRequestHandler<DownloadReportJobQuery, Result<DataExchangeStreamFile>>
{
    /// <inheritdoc />
    public Task<Result<DataExchangeStreamFile>> Handle(
        DownloadReportJobQuery request,
        CancellationToken cancellationToken
    ) => orchestrator.DownloadReportJobAsync(request.JobId, cancellationToken);
}

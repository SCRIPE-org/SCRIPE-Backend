using CRM.Application.Common;
using CRM.Application.DTOs.Catalogs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Handler for <see cref="GetCrmGovernanceCatalogQuery"/>.
/// </summary>
public sealed class GetCrmGovernanceCatalogQueryHandler
    : IRequestHandler<GetCrmGovernanceCatalogQuery, Result<CrmGovernanceCatalogDto>>
{
    /// <summary>
    /// Returns the server-authoritative CRM governance catalog wrapped in <see cref="Result{T}"/>.
    /// </summary>
    public Task<Result<CrmGovernanceCatalogDto>> Handle(
        GetCrmGovernanceCatalogQuery request,
        CancellationToken ct
    ) =>
        Task.FromResult(Result<CrmGovernanceCatalogDto>.Success(CrmGovernanceCatalog.GetCatalog()));
}

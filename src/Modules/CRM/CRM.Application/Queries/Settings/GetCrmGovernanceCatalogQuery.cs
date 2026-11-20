using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Catalogs;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Query to retrieve the server-authoritative CRM workflow &amp; governance catalog.
/// </summary>
public sealed record GetCrmGovernanceCatalogQuery
    : IQuery<Result<CrmGovernanceCatalogDto>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CRM.Enabled";
}

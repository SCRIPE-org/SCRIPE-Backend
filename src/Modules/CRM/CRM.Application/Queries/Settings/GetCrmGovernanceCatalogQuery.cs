using CRM.Application.DTOs.Catalogs;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Query to retrieve the server-authoritative CRM workflow &amp; governance catalog.
/// </summary>
public sealed record GetCrmGovernanceCatalogQuery : IQuery<Result<CrmGovernanceCatalogDto>>;

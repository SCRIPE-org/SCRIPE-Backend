using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CatalogPricing.Application.Queries;

/// <summary>Reads the authoritative standard-rate configuration for one scoped schedulable resource.</summary>
/// <summary>
/// Represents the GetResourceRentalPriceConfigurationQuery type.
/// </summary>
public sealed record GetResourceRentalPriceConfigurationQuery(string SchedulableResourceId)
    : IQuery<Result<ResourceRentalPriceConfigurationDetailResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}

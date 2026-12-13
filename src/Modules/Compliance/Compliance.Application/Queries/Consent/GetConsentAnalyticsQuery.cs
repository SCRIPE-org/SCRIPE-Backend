using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Query criteria record used to fetch records for get consent analytics query.
/// Contains fields such as TenantId.
/// </summary>
public sealed record GetConsentAnalyticsQuery(Guid TenantId)
    : IQuery<Result<ConsentAnalyticsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}

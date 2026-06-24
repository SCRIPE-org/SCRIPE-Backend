using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Query to fetch get consent analytics information.
/// </summary>
public sealed record GetConsentAnalyticsQuery(Guid TenantId) : IQuery<Result<ConsentAnalyticsResponse>>;

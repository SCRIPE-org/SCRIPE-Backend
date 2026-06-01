using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

public record GetConsentAnalyticsQuery(Guid TenantId) : IQuery<Result<ConsentAnalyticsResponse>>;

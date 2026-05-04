using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Consent;

public record GetConsentAnalyticsQuery(Guid TenantId) : IQuery<ConsentAnalyticsResponse>;

using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Retention;

public record GetRetentionPoliciesQuery(Guid TenantId) : IQuery<List<RetentionPolicyResponse>>;

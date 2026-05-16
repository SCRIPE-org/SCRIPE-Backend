using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

public record GetRetentionPoliciesQuery(Guid TenantId) : IRequest<Result<List<RetentionPolicyResponse>>>;

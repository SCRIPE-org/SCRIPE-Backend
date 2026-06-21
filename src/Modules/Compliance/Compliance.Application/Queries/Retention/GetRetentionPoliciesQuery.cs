using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

public sealed record GetRetentionPoliciesQuery(Guid TenantId) : IQuery<Result<List<RetentionPolicyResponse>>>;

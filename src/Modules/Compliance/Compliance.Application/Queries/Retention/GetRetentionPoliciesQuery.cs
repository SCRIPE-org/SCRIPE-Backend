using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Retention;

/// <summary>
/// Query to fetch get retention policies information.
/// </summary>
public sealed record GetRetentionPoliciesQuery(Guid TenantId) : IQuery<Result<List<RetentionPolicyResponse>>>;

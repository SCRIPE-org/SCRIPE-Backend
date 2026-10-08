using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Leads;

/// <summary>Paginated list of leads for the admin panel.</summary>
/// <summary>
/// Represents the GetLeadsQuery type.
/// </summary>
public sealed record GetLeadsQuery(
    int Page = 1,
    int PageSize = 20,
    LeadStatus? Status = null,
    string? Search = null
) : IQuery<Result<PagedResult<PlatformLeadListResponse>>>;

/// <summary>Get a single lead by its encrypted ID.</summary>
/// <summary>
/// Represents the GetLeadByIdQuery type.
/// </summary>
public sealed record GetLeadByIdQuery(string LeadId) : IQuery<Result<PlatformLeadResponse>>;

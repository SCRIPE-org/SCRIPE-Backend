using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Query to retrieve paginated, parent-scoped CRM sales activities.
/// </summary>
public sealed record GetSalesActivitiesQuery(
    string? LeadId = null,
    string? AccountId = null,
    string? OpportunityId = null,
    SalesActivityKind? ActivityKind = null,
    int Page = 1,
    int PageSize = 20,
    IReadOnlyCollection<Guid>? CallerTeamIds = null,
    bool IncludeAllVisible = false,
    string? SortBy = null,
    string? SortDirection = null,
    string? Scope = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
) : IQuery<Result<PagedResult<SalesActivityDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Activities.Enabled";
}

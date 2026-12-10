using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Summary analytics query for Finance receivables, collections, and refunds.</summary>
public sealed record GetVenueMoneySummaryQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<VenueMoneySummaryResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Time-series analytics query for Finance commercial value, collections, and refunds.</summary>
public sealed record GetVenueMoneyTrendQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? Interval = "day",
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<VenueMoneyTrendResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Resource performance analytics query scoped to caller operational grants.</summary>
public sealed record GetVenueMoneyByResourceQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? FacilityResourceProfileId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<VenueMoneyResourcePerformanceResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Time-of-day demand analytics query scoped to caller operational grants.</summary>
public sealed record GetVenueMoneyByTimeOfDayQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<VenueMoneyTimeOfDayResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Payment method breakdown query scoped to caller operational grants.</summary>
public sealed record GetVenueMoneyPaymentMethodsQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<VenueMoneyPaymentMethodsResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

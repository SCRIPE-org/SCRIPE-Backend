using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

public sealed record GetVenueMoneySummaryQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null)
    : IQuery<Result<VenueMoneySummaryResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

public sealed record GetVenueMoneyTrendQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? Interval = "day",
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null)
    : IQuery<Result<VenueMoneyTrendResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

public sealed record GetVenueMoneyByResourceQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? FacilityResourceProfileId = null)
    : IQuery<Result<VenueMoneyResourcePerformanceResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

public sealed record GetVenueMoneyByTimeOfDayQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null)
    : IQuery<Result<VenueMoneyTimeOfDayResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

public sealed record GetVenueMoneyPaymentMethodsQuery(
    DateTime? DateFromUtc = null,
    DateTime? DateToUtc = null,
    string? CurrencyCode = null,
    string? SchedulableResourceId = null,
    string? FacilityResourceProfileId = null)
    : IQuery<Result<VenueMoneyPaymentMethodsResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>
/// Represents the GetCustomerInvoicesQuery type.
/// </summary>
public sealed record GetCustomerInvoicesQuery(
    int Page,
    int PageSize,
    string? ReservationId = null,
    string? PayerPartyId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<CustomerInvoiceListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Represents the GetCustomerInvoiceByIdQuery type.
/// </summary>
public sealed record GetCustomerInvoiceByIdQuery(string Id)
    : IQuery<Result<CustomerInvoiceResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Represents the GetRecordedPaymentsQuery type.
/// </summary>
public sealed record GetRecordedPaymentsQuery(
    int Page,
    int PageSize,
    string? ReservationId = null,
    string? PayerPartyId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<RecordedPaymentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Represents the GetRecordedPaymentByIdQuery type.
/// </summary>
public sealed record GetRecordedPaymentByIdQuery(string Id)
    : IQuery<Result<RecordedPaymentResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Represents the GetRecordedPaymentTimelineQuery type.
/// </summary>
public sealed record GetRecordedPaymentTimelineQuery(string Id)
    : IQuery<Result<RecordedPaymentTimelineResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

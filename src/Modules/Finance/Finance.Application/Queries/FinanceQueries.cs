using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>
/// Paginated customer invoice query enforcing caller operational scope and optional filters.
/// </summary>
public sealed record GetCustomerInvoicesQuery(
    int Page,
    int PageSize,
    string? ReservationId = null,
    string? PayerContactId = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<PagedResult<CustomerInvoiceListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Customer invoice detail query with line-level visibility filtering and cross-branch redaction.
/// </summary>
public sealed record GetCustomerInvoiceByIdQuery(string Id)
    : IQuery<Result<CustomerInvoiceResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Paginated recorded payment query enforcing caller operational scope and optional filters.
/// </summary>
public sealed record GetRecordedPaymentsQuery(
    int Page,
    int PageSize,
    string? ReservationId = null,
    string? PayerContactId = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null
) : IQuery<Result<PagedResult<RecordedPaymentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Recorded payment detail query enforcing caller operational scope.
/// </summary>
public sealed record GetRecordedPaymentByIdQuery(string Id)
    : IQuery<Result<RecordedPaymentResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Recorded payment timeline query returning allocations, receipts, and refunds in scope.
/// </summary>
public sealed record GetRecordedPaymentTimelineQuery(string Id)
    : IQuery<Result<RecordedPaymentTimelineResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

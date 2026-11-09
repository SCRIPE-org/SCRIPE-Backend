using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>
/// Represents the GetCustomerInvoicesQueryHandler type.
/// </summary>
public sealed class GetCustomerInvoicesQueryHandler
    : IRequestHandler<GetCustomerInvoicesQuery, Result<PagedResult<CustomerInvoiceListResponse>>>
{
    private const string Permission = "finance.receivables.view";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetCustomerInvoicesQueryHandler(
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<PagedResult<CustomerInvoiceListResponse>>> Handle(
        GetCustomerInvoicesQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var filters = FinanceQuerySupport.ResolveFilters(
            request.ReservationId,
            request.PayerPartyId,
            _ids,
            _l
        );
        if (!filters.IsSuccess)
            return filters.Error;

        var profileIds = await _invoices.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );
        var (items, totalCount) = await _invoices.GetPagedAsync(
            request.Page,
            request.PageSize,
            filters.Value.ReservationId,
            filters.Value.PayerPartyId,
            accessibleProfileIds,
            ct
        );

        return new PagedResult<CustomerInvoiceListResponse>(
            items.Select(invoice => FinanceQueryMapper.ToInvoiceList(invoice, _ids)).ToList(),
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Represents the GetCustomerInvoiceByIdQueryHandler type.
/// </summary>
public sealed class GetCustomerInvoiceByIdQueryHandler
    : IRequestHandler<GetCustomerInvoiceByIdQuery, Result<CustomerInvoiceResponse>>
{
    private const string Permission = "finance.receivables.view";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetCustomerInvoiceByIdQueryHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _lines = lines;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<CustomerInvoiceResponse>> Handle(
        GetCustomerInvoiceByIdQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var id = FinanceHandlerSupport.ResolveRequiredId(request.Id, _ids, _l);
        if (!id.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var invoice = await _invoices.GetByIdAsync(id.Value, ct);
        if (invoice is null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var scopeResult = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            invoice.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var lines = await _lines.GetByInvoiceIdAsync(invoice.Id, ct);
        return FinanceQueryMapper.ToInvoice(invoice, lines, _ids);
    }
}

/// <summary>
/// Represents the GetRecordedPaymentsQueryHandler type.
/// </summary>
public sealed class GetRecordedPaymentsQueryHandler
    : IRequestHandler<GetRecordedPaymentsQuery, Result<PagedResult<RecordedPaymentResponse>>>
{
    private const string Permission = "finance.payments.view";

    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetRecordedPaymentsQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<PagedResult<RecordedPaymentResponse>>> Handle(
        GetRecordedPaymentsQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var filters = FinanceQuerySupport.ResolveFilters(
            request.ReservationId,
            request.PayerPartyId,
            _ids,
            _l
        );
        if (!filters.IsSuccess)
            return filters.Error;

        var profileIds = await _payments.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );
        var (items, totalCount) = await _payments.GetPagedAsync(
            request.Page,
            request.PageSize,
            filters.Value.ReservationId,
            filters.Value.PayerPartyId,
            accessibleProfileIds,
            ct
        );

        return new PagedResult<RecordedPaymentResponse>(
            items.Select(payment => FinanceResponseMapper.ToPayment(payment, _ids)).ToList(),
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Represents the GetRecordedPaymentByIdQueryHandler type.
/// </summary>
public sealed class GetRecordedPaymentByIdQueryHandler
    : IRequestHandler<GetRecordedPaymentByIdQuery, Result<RecordedPaymentResponse>>
{
    private const string Permission = "finance.payments.view";

    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetRecordedPaymentByIdQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<RecordedPaymentResponse>> Handle(
        GetRecordedPaymentByIdQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var id = FinanceHandlerSupport.ResolveRequiredId(request.Id, _ids, _l);
        if (!id.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var payment = await _payments.GetByIdAsync(id.Value, ct);
        if (payment is null || payment.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var scopeResult = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            payment.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        return FinanceResponseMapper.ToPayment(payment, _ids);
    }
}

/// <summary>Returns append-only allocation, receipt, and refund evidence for one scoped payment.</summary>
/// <summary>
/// Represents the GetRecordedPaymentTimelineQueryHandler type.
/// </summary>
public sealed class GetRecordedPaymentTimelineQueryHandler(
    IRecordedPaymentRepository payments,
    IPaymentAllocationRepository allocations,
    IPaymentReceiptRepository receipts,
    IPaymentRefundRepository refunds,
    FinanceOperationalScopeGuard scope,
    ICurrentUser currentUser,
    IIdEncryptionService ids,
    ILocalizer localizer
) : IRequestHandler<GetRecordedPaymentTimelineQuery, Result<RecordedPaymentTimelineResponse>>
{
    private const string Permission = "finance.payments.view";

    public async Task<Result<RecordedPaymentTimelineResponse>> Handle(
        GetRecordedPaymentTimelineQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            currentUser,
            Permission,
            localizer
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        var id = FinanceHandlerSupport.ResolveRequiredId(request.Id, ids, localizer);
        if (!id.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, localizer["finance.recordNotFound"]);

        var payment = await payments.GetByIdAsync(id.Value, ct);
        if (payment is null || payment.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, localizer["finance.recordNotFound"]);
        var scopeResult = await scope.EnsureCanAccessAsync(
            tenant.Value,
            payment.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var allocationRows = await allocations.GetByPaymentIdAsync(payment.Id, ct);
        var receiptRows = await receipts.GetByRecordedPaymentIdAsync(payment.Id, ct);
        var refundRows = await refunds.GetByRecordedPaymentIdAsync(payment.Id, ct);
        return new RecordedPaymentTimelineResponse(
            FinanceResponseMapper.ToPayment(payment, ids),
            allocationRows.Select(item => FinanceResponseMapper.ToAllocation(item, ids)).ToArray(),
            receiptRows.Select(item => FinanceResponseMapper.ToReceipt(item, ids)).ToArray(),
            refundRows.Select(item => FinanceResponseMapper.ToRefund(item, ids)).ToArray()
        );
    }
}

internal static class FinanceQuerySupport
{
    public static Result<FinanceListFilters> ResolveFilters(
        string? encryptedReservationId,
        string? encryptedPayerPartyId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var reservation = ResolveOptionalId(encryptedReservationId, ids, l);
        if (!reservation.IsSuccess)
            return reservation.Error;
        var payer = ResolveOptionalId(encryptedPayerPartyId, ids, l);
        if (!payer.IsSuccess)
            return payer.Error;

        return new FinanceListFilters(reservation.Value, payer.Value);
    }

    private static Result<Guid?> ResolveOptionalId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
            return (Guid?)null;

        var id = ids.TryDecrypt(encryptedId);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    internal sealed record FinanceListFilters(Guid? ReservationId, Guid? PayerPartyId);
}

internal static class FinanceQueryMapper
{
    public static CustomerInvoiceListResponse ToInvoiceList(
        CustomerInvoice invoice,
        IIdEncryptionService ids
    ) =>
        new(
            ids.Encrypt(invoice.Id),
            invoice.InvoiceNumber,
            invoice.Status,
            ids.Encrypt(invoice.PayerPartyId),
            FinanceResponseMapper.EncryptOptional(invoice.ReservationId, ids),
            FinanceResponseMapper.EncryptOptional(invoice.SchedulableResourceId, ids),
            invoice.CurrencyCode,
            invoice.TotalAmount,
            invoice.AdjustmentAmount,
            invoice.EffectiveTotalAmount,
            invoice.PaidAmount,
            invoice.OutstandingAmount,
            invoice.CreditAmount,
            invoice.IssuedAtUtc,
            invoice.DueAtUtc
        );

    public static CustomerInvoiceResponse ToInvoice(
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> lines,
        IIdEncryptionService ids
    ) =>
        new(
            ids.Encrypt(invoice.Id),
            invoice.InvoiceNumber,
            invoice.Status,
            ids.Encrypt(invoice.CustomerPartyId),
            ids.Encrypt(invoice.PayerPartyId),
            FinanceResponseMapper.EncryptOptional(invoice.ReservationId, ids),
            FinanceResponseMapper.EncryptOptional(invoice.PriceSnapshotId, ids),
            FinanceResponseMapper.EncryptOptional(invoice.SchedulableResourceId, ids),
            FinanceResponseMapper.EncryptOptional(invoice.FacilityResourceProfileId, ids),
            invoice.CurrencyCode,
            invoice.SubtotalAmount,
            invoice.DiscountAmount,
            invoice.TaxAmount,
            invoice.TotalAmount,
            invoice.AdjustmentAmount,
            invoice.EffectiveTotalAmount,
            invoice.PaidAmount,
            invoice.OutstandingAmount,
            invoice.CreditAmount,
            invoice.IssuedAtUtc,
            invoice.DueAtUtc,
            invoice.Source,
            invoice.SourceReference,
            lines
                .Select(line => new CustomerInvoiceLineResponse(
                    ids.Encrypt(line.Id),
                    ids.Encrypt(line.InvoiceId),
                    line.Description,
                    line.LineType,
                    line.Quantity,
                    line.UnitAmount,
                    line.DiscountAmount,
                    line.TaxAmount,
                    line.TotalAmount,
                    line.SortOrder,
                    FinanceResponseMapper.EncryptOptional(line.PriceSnapshotLineId, ids)
                ))
                .ToList()
        );
}

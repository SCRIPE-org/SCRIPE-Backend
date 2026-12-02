using System.Collections.ObjectModel;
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
    private readonly IPartyReader _parties;
    private readonly ILocalizer _l;

    public GetCustomerInvoicesQueryHandler(
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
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

        IReadOnlyList<CustomerInvoice> items;
        int totalCount;
        IReadOnlyDictionary<Guid, string> payerDisplayNames;

        if (FinanceQuerySupport.IsPayerDisplayNameSort(request.SortBy))
        {
            (items, totalCount) = await _invoices.GetPagedAsync(
                request.Page,
                request.PageSize,
                filters.Value.ReservationId,
                filters.Value.PayerPartyId,
                accessibleProfileIds,
                ct
            );

            if (totalCount == 0 || items.Count == 0)
            {
                return new PagedResult<CustomerInvoiceListResponse>(
                    [],
                    totalCount,
                    request.Page,
                    request.PageSize
                );
            }

            (items, payerDisplayNames) =
                await FinanceQuerySupport.SortWithOptionalBoundedLookupAsync(
                    items,
                    totalCount,
                    request.Page,
                    request.PageSize,
                    request.SortDirection,
                    () =>
                        _invoices.GetBoundedMatchingAsync(
                            filters.Value.ReservationId,
                            filters.Value.PayerPartyId,
                            accessibleProfileIds,
                            FinanceQuerySupport.MaxPayerSortRows,
                            ct
                        ),
                    invoice => invoice.PayerPartyId,
                    invoice => invoice.Id,
                    _parties,
                    tenant.Value,
                    ct
                );
        }
        else
        {
            (items, totalCount) =
                string.IsNullOrWhiteSpace(request.SortBy)
                && string.IsNullOrWhiteSpace(request.SortDirection)
                    ? await _invoices.GetPagedAsync(
                        request.Page,
                        request.PageSize,
                        filters.Value.ReservationId,
                        filters.Value.PayerPartyId,
                        accessibleProfileIds,
                        ct
                    )
                    : await _invoices.GetPagedAsync(
                        request.Page,
                        request.PageSize,
                        filters.Value.ReservationId,
                        filters.Value.PayerPartyId,
                        accessibleProfileIds,
                        request.SortBy,
                        request.SortDirection,
                        ct
                    );

            payerDisplayNames = await FinanceQuerySupport.ResolvePartyDisplayNamesAsync(
                _parties,
                tenant.Value,
                items.Select(invoice => invoice.PayerPartyId),
                ct
            );
        }

        return new PagedResult<CustomerInvoiceListResponse>(
            items
                .Select(invoice =>
                    FinanceQueryMapper.ToInvoiceList(
                        invoice,
                        _ids,
                        FinanceQuerySupport.GetDisplayNameOrDefault(
                            payerDisplayNames,
                            invoice.PayerPartyId
                        )
                    )
                )
                .ToList(),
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
    private readonly IPartyReader _parties;
    private readonly ILocalizer _l;

    public GetCustomerInvoiceByIdQueryHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _lines = lines;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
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
        var payerDisplayName = await FinanceQuerySupport.ResolvePartyDisplayNameAsync(
            _parties,
            tenant.Value,
            invoice.PayerPartyId,
            ct
        );
        return FinanceQueryMapper.ToInvoice(invoice, lines, _ids, payerDisplayName);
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
    private readonly IPartyReader _parties;
    private readonly ILocalizer _l;

    public GetRecordedPaymentsQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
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

        IReadOnlyList<RecordedPayment> items;
        int totalCount;
        IReadOnlyDictionary<Guid, string> payerDisplayNames;

        if (FinanceQuerySupport.IsPayerDisplayNameSort(request.SortBy))
        {
            (items, totalCount) = await _payments.GetPagedAsync(
                request.Page,
                request.PageSize,
                filters.Value.ReservationId,
                filters.Value.PayerPartyId,
                accessibleProfileIds,
                ct
            );

            if (totalCount == 0 || items.Count == 0)
            {
                return new PagedResult<RecordedPaymentResponse>(
                    [],
                    totalCount,
                    request.Page,
                    request.PageSize
                );
            }

            (items, payerDisplayNames) =
                await FinanceQuerySupport.SortWithOptionalBoundedLookupAsync(
                    items,
                    totalCount,
                    request.Page,
                    request.PageSize,
                    request.SortDirection,
                    () =>
                        _payments.GetBoundedMatchingAsync(
                            filters.Value.ReservationId,
                            filters.Value.PayerPartyId,
                            accessibleProfileIds,
                            FinanceQuerySupport.MaxPayerSortRows,
                            ct
                        ),
                    payment => payment.PayerPartyId,
                    payment => payment.Id,
                    _parties,
                    tenant.Value,
                    ct
                );
        }
        else
        {
            (items, totalCount) =
                string.IsNullOrWhiteSpace(request.SortBy)
                && string.IsNullOrWhiteSpace(request.SortDirection)
                    ? await _payments.GetPagedAsync(
                        request.Page,
                        request.PageSize,
                        filters.Value.ReservationId,
                        filters.Value.PayerPartyId,
                        accessibleProfileIds,
                        ct
                    )
                    : await _payments.GetPagedAsync(
                        request.Page,
                        request.PageSize,
                        filters.Value.ReservationId,
                        filters.Value.PayerPartyId,
                        accessibleProfileIds,
                        request.SortBy,
                        request.SortDirection,
                        ct
                    );

            payerDisplayNames = await FinanceQuerySupport.ResolvePartyDisplayNamesAsync(
                _parties,
                tenant.Value,
                items.Select(payment => payment.PayerPartyId),
                ct
            );
        }

        return new PagedResult<RecordedPaymentResponse>(
            items
                .Select(payment =>
                    FinanceResponseMapper.ToPayment(payment, _ids) with
                    {
                        PayerDisplayName = FinanceQuerySupport.GetDisplayNameOrDefault(
                            payerDisplayNames,
                            payment.PayerPartyId
                        ),
                    }
                )
                .ToList(),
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
    private readonly IPartyReader _parties;
    private readonly ILocalizer _l;

    public GetRecordedPaymentByIdQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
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

        var payerDisplayName = await FinanceQuerySupport.ResolvePartyDisplayNameAsync(
            _parties,
            tenant.Value,
            payment.PayerPartyId,
            ct
        );
        return FinanceResponseMapper.ToPayment(payment, _ids) with
        {
            PayerDisplayName = payerDisplayName,
        };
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
    IPartyReader parties,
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
        var payerDisplayName = await FinanceQuerySupport.ResolvePartyDisplayNameAsync(
            parties,
            tenant.Value,
            payment.PayerPartyId,
            ct
        );
        return new RecordedPaymentTimelineResponse(
            FinanceResponseMapper.ToPayment(payment, ids) with
            {
                PayerDisplayName = payerDisplayName,
            },
            allocationRows.Select(item => FinanceResponseMapper.ToAllocation(item, ids)).ToArray(),
            receiptRows.Select(item => FinanceResponseMapper.ToReceipt(item, ids)).ToArray(),
            refundRows.Select(item => FinanceResponseMapper.ToRefund(item, ids)).ToArray()
        );
    }
}

internal static class FinanceQuerySupport
{
    public const int MaxPayerSortRows = 1000;

    public static bool IsPayerDisplayNameSort(string? sortBy) =>
        string.Equals(sortBy?.Trim(), "payerdisplayname", StringComparison.OrdinalIgnoreCase);

    public static async Task<(
        IReadOnlyList<T> Items,
        IReadOnlyDictionary<Guid, string> DisplayNames
    )> SortWithOptionalBoundedLookupAsync<T>(
        IReadOnlyList<T> pageItems,
        int totalCount,
        int page,
        int pageSize,
        string? sortDirection,
        Func<Task<IReadOnlyList<T>>> fetchBoundedAsync,
        Func<T, Guid> getPayerId,
        Func<T, Guid> getId,
        IPartyReader parties,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (totalCount > pageItems.Count && totalCount <= MaxPayerSortRows)
        {
            var bounded = await fetchBoundedAsync();
            if (bounded.Count > 0)
            {
                return await SortAndSliceByPayerDisplayNameAsync(
                    bounded,
                    page,
                    pageSize,
                    sortDirection,
                    getPayerId,
                    getId,
                    parties,
                    tenantId,
                    sliceToPage: true,
                    ct
                );
            }
        }

        return await SortAndSliceByPayerDisplayNameAsync(
            pageItems,
            page,
            pageSize,
            sortDirection,
            getPayerId,
            getId,
            parties,
            tenantId,
            sliceToPage: false,
            ct
        );
    }

    public static async Task<(
        IReadOnlyList<T> Items,
        IReadOnlyDictionary<Guid, string> DisplayNames
    )> SortAndSliceByPayerDisplayNameAsync<T>(
        IReadOnlyList<T> source,
        int page,
        int pageSize,
        string? sortDirection,
        Func<T, Guid> getPayerId,
        Func<T, Guid> getId,
        IPartyReader parties,
        Guid tenantId,
        bool sliceToPage,
        CancellationToken ct
    )
    {
        var displayNames = await ResolvePartyDisplayNamesAsync(
            parties,
            tenantId,
            source.Select(getPayerId),
            ct
        );
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        var ordered = descending
            ? source
                .OrderByDescending(
                    item => GetDisplayNameOrDefault(displayNames, getPayerId(item)) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(getId)
            : source
                .OrderBy(
                    item => GetDisplayNameOrDefault(displayNames, getPayerId(item)) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(getId);

        if (!sliceToPage)
            return (ordered.ToList(), displayNames);

        var normalizedPage = Math.Max(page, 1);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var paged = ordered
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToList();
        return (paged, displayNames);
    }

    public static async Task<IReadOnlyDictionary<Guid, string>> ResolvePartyDisplayNamesAsync(
        IPartyReader parties,
        Guid tenantId,
        IEnumerable<Guid> partyIds,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty)
            return ReadOnlyDictionary<Guid, string>.Empty;

        var distinctIds = partyIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
            return ReadOnlyDictionary<Guid, string>.Empty;

        return await parties.GetDisplayNamesByIdsAsync(tenantId, distinctIds, ct)
            ?? ReadOnlyDictionary<Guid, string>.Empty;
    }

    public static async Task<string?> ResolvePartyDisplayNameAsync(
        IPartyReader parties,
        Guid tenantId,
        Guid partyId,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty || partyId == Guid.Empty)
            return null;

        var names = await parties.GetDisplayNamesByIdsAsync(tenantId, [partyId], ct);
        return GetDisplayNameOrDefault(names, partyId);
    }

    public static string? GetDisplayNameOrDefault(
        IReadOnlyDictionary<Guid, string>? names,
        Guid partyId
    ) =>
        partyId != Guid.Empty
        && names is not null
        && names.TryGetValue(partyId, out var displayName)
        && !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : null;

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
        IIdEncryptionService ids,
        string? payerDisplayName = null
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
            invoice.DueAtUtc,
            payerDisplayName
        );

    public static CustomerInvoiceResponse ToInvoice(
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> lines,
        IIdEncryptionService ids,
        string? payerDisplayName = null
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
                .ToList(),
            payerDisplayName
        );
}

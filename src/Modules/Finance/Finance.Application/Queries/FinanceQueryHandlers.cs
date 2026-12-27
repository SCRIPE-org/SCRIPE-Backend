using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>
/// Queries paginated tenant customer invoices constrained by caller operational scope.
/// </summary>
public sealed class GetCustomerInvoicesQueryHandler
    : IRequestHandler<GetCustomerInvoicesQuery, Result<PagedResult<CustomerInvoiceListResponse>>>
{
    private const string Permission = "finance.receivables.view";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IContactReader _contacts;
    private readonly ILocalizer _l;

    public GetCustomerInvoicesQueryHandler(
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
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
            request.PayerContactId,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            _ids,
            _l
        );
        if (!filters.IsSuccess)
            return filters.Error;

        var candidates = await _invoices.GetDistinctScopeCandidatesAsync(ct);
        var scopeFilter = await _scope.ResolveAccessibleScopeAsync(
            tenant.Value,
            candidates,
            filters.Value.BranchId,
            filters.Value.SiteId,
            filters.Value.DepartmentId,
            ct: ct
        );
        if (!scopeFilter.IsSuccess)
            return scopeFilter.Error;

        IReadOnlyList<CustomerInvoice> items;
        int totalCount;
        IReadOnlyDictionary<Guid, string> payerDisplayNames;

        if (FinanceQuerySupport.IsPayerDisplayNameSort(request.SortBy))
        {
            (items, totalCount) = await _invoices.GetScopedPagedAsync(
                request.Page,
                request.PageSize,
                filters.Value.ReservationId,
                filters.Value.PayerContactId,
                scopeFilter.Value,
                sortBy: null,
                sortDirection: null,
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
                        _invoices.GetScopedBoundedMatchingAsync(
                            filters.Value.ReservationId,
                            filters.Value.PayerContactId,
                            scopeFilter.Value,
                            FinanceQuerySupport.MaxPayerSortRows,
                            ct
                        ),
                    invoice => invoice.PayerContactId,
                    invoice => invoice.Id,
                    _contacts,
                    tenant.Value,
                    ct
                );
        }
        else
        {
            (items, totalCount) = await _invoices.GetScopedPagedAsync(
                request.Page,
                request.PageSize,
                filters.Value.ReservationId,
                filters.Value.PayerContactId,
                scopeFilter.Value,
                request.SortBy,
                request.SortDirection,
                ct
            );

            payerDisplayNames = await FinanceQuerySupport.ResolveContactDisplayNamesAsync(
                _contacts,
                tenant.Value,
                items.Select(invoice => invoice.PayerContactId),
                ct
            );
        }

        var headerVisibility = new Dictionary<Guid, bool>(items.Count);
        foreach (var invoice in items)
        {
            headerVisibility[invoice.Id] =
                scopeFilter.Value.IsTenantWide
                || invoice.ScopeLevel != OperationalScopeLevel.Consolidated
                || (
                    await _scope.EnsureCanAccessInvoiceHeaderAsync(tenant.Value, invoice, ct)
                ).IsSuccess;
        }

        return new PagedResult<CustomerInvoiceListResponse>(
            items
                .Select(invoice =>
                    FinanceQueryMapper.ToInvoiceList(
                        invoice,
                        _ids,
                        FinanceQuerySupport.GetDisplayNameOrDefault(
                            payerDisplayNames,
                            invoice.PayerContactId
                        ),
                        headerVisibility[invoice.Id]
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
/// Queries one customer invoice detail with line-level scope checks and single redacted rollup
/// for unauthorized lines on consolidated invoices.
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
    private readonly IContactReader _contacts;
    private readonly ILocalizer _l;

    public GetCustomerInvoiceByIdQueryHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer
    )
    {
        _invoices = invoices;
        _lines = lines;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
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
        if (invoice is null || invoice.IsDeleted || invoice.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var headerResult = await _scope.EnsureCanAccessInvoiceHeaderAsync(
            tenant.Value,
            invoice,
            ct
        );
        var headerAccessible = headerResult.IsSuccess;
        var isTenantWide = await _scope.HasTenantWideScopeAsync(tenant.Value, ct);

        var allLines = (await _lines.GetByInvoiceIdAsync(invoice.Id, ct))
            .Where(l => !l.IsDeleted && l.TenantId == tenant.Value)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .ToList();

        if (!headerAccessible && invoice.ScopeLevel != OperationalScopeLevel.Consolidated)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var visibleLines = new List<CustomerInvoiceLine>(allLines.Count);
        var redactedLines = new List<CustomerInvoiceLine>();
        if (isTenantWide)
        {
            visibleLines.AddRange(allLines);
        }
        else
        {
            foreach (var line in allLines)
            {
                var lineAccess = await _scope.EnsureCanAccessLineAsync(
                    tenant.Value,
                    invoice,
                    line,
                    ct
                );
                if (lineAccess.IsSuccess)
                    visibleLines.Add(line);
                else
                    redactedLines.Add(line);
            }
        }

        if (!headerAccessible && visibleLines.Count == 0)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var payerDisplayName = await FinanceQuerySupport.ResolveContactDisplayNameAsync(
            _contacts,
            tenant.Value,
            invoice.PayerContactId,
            ct
        );
        return FinanceQueryMapper.ToInvoice(
            invoice,
            visibleLines,
            redactedLines,
            headerAccessible,
            _ids,
            _l,
            payerDisplayName
        );
    }
}

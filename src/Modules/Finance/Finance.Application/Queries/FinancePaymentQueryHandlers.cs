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
/// Queries paginated tenant recorded payments constrained by caller operational scope.
/// </summary>
public sealed class GetRecordedPaymentsQueryHandler
    : IRequestHandler<GetRecordedPaymentsQuery, Result<PagedResult<RecordedPaymentResponse>>>
{
    private const string Permission = "finance.payments.view";

    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IContactReader _contacts;
    private readonly ILocalizer _l;

    public GetRecordedPaymentsQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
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
            request.PayerContactId,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            _ids,
            _l
        );
        if (!filters.IsSuccess)
            return filters.Error;

        var candidates = await _payments.GetDistinctScopeCandidatesAsync(ct);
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

        IReadOnlyList<RecordedPayment> items;
        int totalCount;
        IReadOnlyDictionary<Guid, string> payerDisplayNames;

        if (FinanceQuerySupport.IsPayerDisplayNameSort(request.SortBy))
        {
            (items, totalCount) = await _payments.GetScopedPagedAsync(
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
                        _payments.GetScopedBoundedMatchingAsync(
                            filters.Value.ReservationId,
                            filters.Value.PayerContactId,
                            scopeFilter.Value,
                            FinanceQuerySupport.MaxPayerSortRows,
                            ct
                        ),
                    payment => payment.PayerContactId,
                    payment => payment.Id,
                    _contacts,
                    tenant.Value,
                    ct
                );
        }
        else
        {
            (items, totalCount) = await _payments.GetScopedPagedAsync(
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
                items.Select(payment => payment.PayerContactId),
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
                            payment.PayerContactId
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
/// Queries one recorded payment by encrypted id while enforcing operational scope.
/// </summary>
public sealed class GetRecordedPaymentByIdQueryHandler
    : IRequestHandler<GetRecordedPaymentByIdQuery, Result<RecordedPaymentResponse>>
{
    private const string Permission = "finance.payments.view";

    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IContactReader _contacts;
    private readonly ILocalizer _l;

    public GetRecordedPaymentByIdQueryHandler(
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer
    )
    {
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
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
        if (payment is null || payment.IsDeleted || payment.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var scopeResult = await _scope.EnsureCanAccessPaymentAsync(tenant.Value, payment, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var payerDisplayName = await FinanceQuerySupport.ResolveContactDisplayNameAsync(
            _contacts,
            tenant.Value,
            payment.PayerContactId,
            ct
        );
        return FinanceResponseMapper.ToPayment(payment, _ids) with
        {
            PayerDisplayName = payerDisplayName,
        };
    }
}

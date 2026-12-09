using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Application.Queries;

/// <summary>
/// Handles Finance resource performance breakdown queries constrained by operational scope.
/// </summary>
public sealed class GetVenueMoneyByResourceQueryHandler
    : IRequestHandler<GetVenueMoneyByResourceQuery, Result<VenueMoneyResourcePerformanceResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetVenueMoneyByResourceQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        IRecordedPaymentRepository? payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public GetVenueMoneyByResourceQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
        : this(analytics, invoices, null, scope, currentUser, ids, localizer) { }

    public async Task<Result<VenueMoneyResourcePerformanceResponse>> Handle(
        GetVenueMoneyByResourceQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceAnalyticsAuthorizationHelper.RequireTenantAndFinancePermission(
            _currentUser,
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var resolved = await FinanceAnalyticsAuthorizationHelper.ResolveScopeAsync(
            tenant.Value,
            schedulableResourceId: null,
            request.FacilityResourceProfileId,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            _invoices,
            _payments,
            _scope,
            _ids,
            _l,
            ct
        );
        if (!resolved.IsSuccess)
            return resolved.Error;

        var rawItems = await _analytics.GetScopedByResourceAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resolved.Value.Scope,
            ct
        );

        var mapped = rawItems
            .Select(item =>
            {
                var resId = Guid.TryParse(item.ResourceId, out var g)
                    ? _ids.Encrypt(g)
                    : item.ResourceId;
                return new VenueMoneyResourcePerformance(
                    resId,
                    item.CommercialValue,
                    item.Collected,
                    item.Outstanding,
                    item.InvoiceCount,
                    item.PaymentCount,
                    item.CurrencyCode
                );
            })
            .ToList();

        return new VenueMoneyResourcePerformanceResponse(mapped);
    }
}

/// <summary>
/// Handles Finance time-of-day distribution analytics constrained by operational scope.
/// </summary>
public sealed class GetVenueMoneyByTimeOfDayQueryHandler
    : IRequestHandler<GetVenueMoneyByTimeOfDayQuery, Result<VenueMoneyTimeOfDayResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetVenueMoneyByTimeOfDayQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        IRecordedPaymentRepository? payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public GetVenueMoneyByTimeOfDayQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
        : this(analytics, invoices, null, scope, currentUser, ids, localizer) { }

    public async Task<Result<VenueMoneyTimeOfDayResponse>> Handle(
        GetVenueMoneyByTimeOfDayQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceAnalyticsAuthorizationHelper.RequireTenantAndFinancePermission(
            _currentUser,
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var resolved = await FinanceAnalyticsAuthorizationHelper.ResolveScopeAsync(
            tenant.Value,
            request.SchedulableResourceId,
            request.FacilityResourceProfileId,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            _invoices,
            _payments,
            _scope,
            _ids,
            _l,
            ct
        );
        if (!resolved.IsSuccess)
            return resolved.Error;

        var buckets = await _analytics.GetScopedByTimeOfDayAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resolved.Value.ResourceId,
            resolved.Value.Scope,
            ct
        );

        return new VenueMoneyTimeOfDayResponse(buckets);
    }
}

/// <summary>
/// Handles Finance payment method distribution analytics constrained by operational scope.
/// </summary>
public sealed class GetVenueMoneyPaymentMethodsQueryHandler
    : IRequestHandler<GetVenueMoneyPaymentMethodsQuery, Result<VenueMoneyPaymentMethodsResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository? _invoices;
    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetVenueMoneyPaymentMethodsQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository? invoices,
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public GetVenueMoneyPaymentMethodsQueryHandler(
        IFinanceAnalyticsRepository analytics,
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
        : this(analytics, null, payments, scope, currentUser, ids, localizer) { }

    public async Task<Result<VenueMoneyPaymentMethodsResponse>> Handle(
        GetVenueMoneyPaymentMethodsQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceAnalyticsAuthorizationHelper.RequireTenantAndFinancePermission(
            _currentUser,
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var resolved = await FinanceAnalyticsAuthorizationHelper.ResolveScopeAsync(
            tenant.Value,
            request.SchedulableResourceId,
            request.FacilityResourceProfileId,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            _invoices,
            _payments,
            _scope,
            _ids,
            _l,
            ct
        );
        if (!resolved.IsSuccess)
            return resolved.Error;

        var items = await _analytics.GetScopedPaymentMethodsAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resolved.Value.ResourceId,
            resolved.Value.Scope,
            ct
        );

        return new VenueMoneyPaymentMethodsResponse(items);
    }
}

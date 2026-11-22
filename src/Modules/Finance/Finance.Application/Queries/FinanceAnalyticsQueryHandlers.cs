using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

internal static class FinanceAnalyticsAuthorizationHelper
{
    public static Result<Guid> RequireTenantAndFinancePermission(
        ICurrentUser currentUser,
        ILocalizer l
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, l["finance.tenantRequired"]);

        var canViewReceivables = currentUser.HasPermission("finance.receivables.view");
        var canViewPayments = currentUser.HasPermission("finance.payments.view");

        // Every analytics response combines receivables and payment facts. Requiring
        // both permissions keeps the shared endpoint from disclosing the other category
        // to a principal who can view only one of them.
        if (!canViewReceivables || !canViewPayments)
            return Error.Forbidden(ErrorCodes.Forbidden, l["finance.permissionDenied"]);

        return tenantId.Value;
    }

    public static Guid? ResolveId(string? encryptedOrPlainId, IIdEncryptionService ids)
    {
        if (string.IsNullOrWhiteSpace(encryptedOrPlainId))
            return null;
        var decrypted = ids.TryDecrypt(encryptedOrPlainId);
        if (decrypted.HasValue)
            return decrypted.Value;
        return Guid.TryParse(encryptedOrPlainId, out var parsed) ? parsed : null;
    }
}

public sealed class GetVenueMoneySummaryQueryHandler
    : IRequestHandler<GetVenueMoneySummaryQuery, Result<VenueMoneySummaryResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetVenueMoneySummaryQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<VenueMoneySummaryResponse>> Handle(
        GetVenueMoneySummaryQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceAnalyticsAuthorizationHelper.RequireTenantAndFinancePermission(
            _currentUser,
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var resourceId = FinanceAnalyticsAuthorizationHelper.ResolveId(
            request.SchedulableResourceId,
            _ids
        );
        var profileIds = await _invoices.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );

        var items = await _analytics.GetSummaryAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resourceId,
            accessibleProfileIds,
            ct
        );

        var primary = items.FirstOrDefault();
        return new VenueMoneySummaryResponse(items, primary);
    }
}

public sealed class GetVenueMoneyTrendQueryHandler
    : IRequestHandler<GetVenueMoneyTrendQuery, Result<VenueMoneyTrendResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetVenueMoneyTrendQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<VenueMoneyTrendResponse>> Handle(
        GetVenueMoneyTrendQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceAnalyticsAuthorizationHelper.RequireTenantAndFinancePermission(
            _currentUser,
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;

        var from = request.DateFromUtc ?? DateTime.UtcNow.Date.AddDays(-30);
        var to = request.DateToUtc ?? DateTime.UtcNow.Date.AddDays(1);
        var interval = string.Equals(request.Interval, "hour", StringComparison.OrdinalIgnoreCase)
            ? "hour"
            : "day";

        var resourceId = FinanceAnalyticsAuthorizationHelper.ResolveId(
            request.SchedulableResourceId,
            _ids
        );
        var profileIds = await _invoices.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );

        var buckets = await _analytics.GetTrendAsync(
            tenant.Value,
            from,
            to,
            interval,
            request.CurrencyCode,
            resourceId,
            accessibleProfileIds,
            ct
        );

        return new VenueMoneyTrendResponse(buckets);
    }
}

public sealed class GetVenueMoneyByResourceQueryHandler
    : IRequestHandler<GetVenueMoneyByResourceQuery, Result<VenueMoneyResourcePerformanceResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetVenueMoneyByResourceQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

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

        var profileIds = await _invoices.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );

        var rawItems = await _analytics.GetByResourceAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            accessibleProfileIds,
            ct
        );

        var mapped = rawItems
            .Select(item =>
            {
                var resId = item.ResourceId;
                if (Guid.TryParse(resId, out var g))
                {
                    resId = _ids.Encrypt(g);
                }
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

public sealed class GetVenueMoneyByTimeOfDayQueryHandler
    : IRequestHandler<GetVenueMoneyByTimeOfDayQuery, Result<VenueMoneyTimeOfDayResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetVenueMoneyByTimeOfDayQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _invoices = invoices;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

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

        var resourceId = FinanceAnalyticsAuthorizationHelper.ResolveId(
            request.SchedulableResourceId,
            _ids
        );
        var profileIds = await _invoices.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );

        var buckets = await _analytics.GetByTimeOfDayAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resourceId,
            accessibleProfileIds,
            ct
        );

        return new VenueMoneyTimeOfDayResponse(buckets);
    }
}

public sealed class GetVenueMoneyPaymentMethodsQueryHandler
    : IRequestHandler<GetVenueMoneyPaymentMethodsQuery, Result<VenueMoneyPaymentMethodsResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly IRecordedPaymentRepository _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    public GetVenueMoneyPaymentMethodsQueryHandler(
        IFinanceAnalyticsRepository analytics,
        IRecordedPaymentRepository payments,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
    {
        _analytics = analytics;
        _payments = payments;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
    }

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

        var resourceId = FinanceAnalyticsAuthorizationHelper.ResolveId(
            request.SchedulableResourceId,
            _ids
        );
        var profileIds = await _payments.GetDistinctFacilityResourceProfileIdsAsync(ct);
        var accessibleProfileIds = await _scope.GetAccessibleProfileIdsAsync(
            tenant.Value,
            profileIds,
            ct
        );

        var items = await _analytics.GetPaymentMethodsAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resourceId,
            accessibleProfileIds,
            ct
        );

        return new VenueMoneyPaymentMethodsResponse(items);
    }
}

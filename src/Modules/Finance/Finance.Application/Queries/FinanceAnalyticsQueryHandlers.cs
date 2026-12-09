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
        if (!canViewReceivables || !canViewPayments)
            return Error.Forbidden(ErrorCodes.Forbidden, l["finance.permissionDenied"]);

        return tenantId.Value;
    }

    public static Result<Guid?> ResolveEncryptedId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    ) => FinanceQuerySupport.ResolveOptionalId(encryptedId, ids, l);

    public static async Task<
        Result<(FinanceScopeQueryFilter Scope, Guid? ResourceId)>
    > ResolveScopeAsync(
        Guid tenantId,
        string? schedulableResourceId,
        string? facilityResourceProfileId,
        string? branchId,
        string? siteId,
        string? departmentId,
        ICustomerInvoiceRepository? invoices,
        IRecordedPaymentRepository? payments,
        FinanceOperationalScopeGuard scopeGuard,
        IIdEncryptionService ids,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var res = ResolveEncryptedId(schedulableResourceId, ids, l);
        if (!res.IsSuccess)
            return res.Error;
        var profile = ResolveEncryptedId(facilityResourceProfileId, ids, l);
        if (!profile.IsSuccess)
            return profile.Error;
        var branch = ResolveEncryptedId(branchId, ids, l);
        if (!branch.IsSuccess)
            return branch.Error;
        var site = ResolveEncryptedId(siteId, ids, l);
        if (!site.IsSuccess)
            return site.Error;
        var department = ResolveEncryptedId(departmentId, ids, l);
        if (!department.IsSuccess)
            return department.Error;

        var invCandidates = invoices is not null
            ? await invoices.GetDistinctScopeCandidatesAsync(ct)
            : new FinanceScopeCandidates([], [], [], []);
        var payCandidates = payments is not null
            ? await payments.GetDistinctScopeCandidatesAsync(ct)
            : new FinanceScopeCandidates([], [], [], []);

        var unioned = new FinanceScopeCandidates(
            invCandidates.BranchIds.Concat(payCandidates.BranchIds).Distinct().ToArray(),
            invCandidates.DepartmentIds.Concat(payCandidates.DepartmentIds).Distinct().ToArray(),
            invCandidates.SiteIds.Concat(payCandidates.SiteIds).Distinct().ToArray(),
            invCandidates.ProfileTargets.Concat(payCandidates.ProfileTargets).Distinct().ToArray()
        );

        var scopeFilter = await scopeGuard.ResolveAccessibleScopeAsync(
            tenantId,
            unioned,
            branch.Value,
            site.Value,
            department.Value,
            profile.Value,
            ct
        );
        if (!scopeFilter.IsSuccess)
            return scopeFilter.Error;

        return (scopeFilter.Value, res.Value);
    }
}

/// <summary>
/// Handles Finance monetary summary analytics across scoped invoices, payments, and refunds.
/// </summary>
public sealed class GetVenueMoneySummaryQueryHandler
    : IRequestHandler<GetVenueMoneySummaryQuery, Result<VenueMoneySummaryResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetVenueMoneySummaryQueryHandler(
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

    public GetVenueMoneySummaryQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
        : this(analytics, invoices, null, scope, currentUser, ids, localizer) { }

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

        var items = await _analytics.GetScopedSummaryAsync(
            tenant.Value,
            request.DateFromUtc,
            request.DateToUtc,
            request.CurrencyCode,
            resolved.Value.ResourceId,
            resolved.Value.Scope,
            ct
        );

        var primary = items.FirstOrDefault(x => x.CurrencyCode == "EGP") ?? items.FirstOrDefault();
        return new VenueMoneySummaryResponse(items, primary);
    }
}

/// <summary>
/// Handles Finance time-series trend analytics across scoped invoices, payments, and refunds.
/// </summary>
public sealed class GetVenueMoneyTrendQueryHandler
    : IRequestHandler<GetVenueMoneyTrendQuery, Result<VenueMoneyTrendResponse>>
{
    private readonly IFinanceAnalyticsRepository _analytics;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetVenueMoneyTrendQueryHandler(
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

    public GetVenueMoneyTrendQueryHandler(
        IFinanceAnalyticsRepository analytics,
        ICustomerInvoiceRepository invoices,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer
    )
        : this(analytics, invoices, null, scope, currentUser, ids, localizer) { }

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

        var fromUtc = request.DateFromUtc ?? DateTime.UtcNow.AddDays(-30).Date;
        var toUtc = request.DateToUtc ?? DateTime.UtcNow;
        var interval = string.Equals(request.Interval, "hour", StringComparison.OrdinalIgnoreCase)
            ? "hour"
            : "day";

        var buckets = await _analytics.GetScopedTrendAsync(
            tenant.Value,
            fromUtc,
            toUtc,
            interval,
            request.CurrencyCode,
            resolved.Value.ResourceId,
            resolved.Value.Scope,
            ct
        );

        return new VenueMoneyTrendResponse(buckets);
    }
}

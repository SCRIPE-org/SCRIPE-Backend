using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Exceptions;
using Entitlements.Application.Queries;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Returns the Stripe Express dashboard login link for a tenant.
/// Catches StripeConnectException to return localized errors (OWASP A07).
/// </summary>
public sealed class GetConnectDashboardLinkQueryHandler
    : IRequestHandler<GetConnectDashboardLinkQuery, Result<string>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetConnectDashboardLinkQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<string>> Handle(
        GetConnectDashboardLinkQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        if (!account.IsFullyOnboarded)
            return Error.Conflict(_localizer["stripeConnect.notFullyOnboarded"]);

        try
        {
            var url = await _connectService.CreateDashboardLoginLinkAsync(account.StripeAccountId, ct);
            return url;
        }
        catch (StripeConnectException)
        {
            return Error.Problem(_localizer["stripeConnect.apiError"]);
        }
    }
}

/// <summary>
/// Returns commission trend data points for charting.
/// </summary>
public sealed class GetCommissionTrendsQueryHandler
    : IRequestHandler<GetCommissionTrendsQuery, Result<IReadOnlyList<CommissionTrendPoint>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetCommissionTrendsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<IReadOnlyList<CommissionTrendPoint>>> Handle(
        GetCommissionTrendsQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty)
                return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        }

        var trends = await _commissionRepo.GetDailyTrendsAsync(request.Days, tenantId, ct);
        var result = trends.Select(t => new CommissionTrendPoint(t.Date, t.Amount, t.Count))
            .ToList();

        return result;
    }
}

/// <summary>
/// Returns top revenue-generating tenants.
/// </summary>
public sealed class GetTopTenantsQueryHandler
    : IRequestHandler<GetTopTenantsQuery, Result<IReadOnlyList<TopTenantResponse>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetTopTenantsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<TopTenantResponse>>> Handle(
        GetTopTenantsQuery request,
        CancellationToken ct
    )
    {
        var topTenants = await _commissionRepo.GetTopTenantsAsync(
            request.Top, request.FromDate, ct
        );

        var result = topTenants.Select(t => new TopTenantResponse(
            TenantId: _idEncryption.Encrypt(t.TenantId),
            TotalCommission: t.TotalCommission,
            TransactionCount: t.TransactionCount
        )).ToList();

        return result;
    }
}


using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Commission calculation engine for Stripe Connect platform fees.
///
/// Resolution chain (highest priority first):
/// 1. Tenant-level override (TenantPaymentConfiguration.CommissionPercent/Fixed)
/// 2. Edition-level override (future: EditionCommission table)
/// 3. Platform default (from StripeSettings.PlatformFee)
/// </summary>
public class CommissionService : ICommissionService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly StripeSettings _settings;
    private readonly ILogger<CommissionService> _logger;

    public CommissionService(
        IServiceScopeFactory scopeFactory,
        IOptions<StripeSettings> settings,
        ILogger<CommissionService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<CommissionResult> CalculateAsync(
        Guid tenantId,
        Guid? editionId,
        decimal chargeAmount,
        Currency currency,
        CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        // 1. Check tenant-level override
        var tenantConfig = await db.TenantPaymentConfigurations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, ct);

        decimal percent;
        decimal fixedAmount;
        string source;

        if (tenantConfig?.CommissionPercent.HasValue == true)
        {
            percent = tenantConfig.CommissionPercent.Value;
            fixedAmount = tenantConfig.CommissionFixed ?? 0;
            source = "TenantOverride";
        }
        else
        {
            // 3. Platform default
            percent = _settings.PlatformFee.DefaultPercent;
            fixedAmount = _settings.PlatformFee.DefaultFixedCents / 100m;
            source = "PlatformDefault";
        }

        var feeAmount = Math.Round((chargeAmount * percent / 100m) + fixedAmount, 2);
        var netAmount = chargeAmount - feeAmount;

        _logger.LogDebug(
            "Commission for tenant {TenantId}: {Percent}% + {Fixed} = {Fee} (source: {Source})",
            tenantId, percent, fixedAmount, feeAmount, source);

        return new CommissionResult(feeAmount, netAmount, percent, fixedAmount, source);
    }
}

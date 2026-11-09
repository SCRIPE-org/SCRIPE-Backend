using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module abstraction to allow Identity to trigger edition assignments
/// in the Entitlements module without a direct project dependency.
/// </summary>
public interface ITenantSubscriptionManager
{
    /// <summary>
    /// Assigns an edition to a tenant.
    /// </summary>
    Task<Result<string>> AssignEditionAsync(
        string tenantId,
        string editionId,
        string? subscriptionType,
        DateTime? endDate,
        string currency,
        bool skipPayment,
        decimal? negotiatedAmount,
        string? negotiatedCurrency,
        CancellationToken ct = default,
        string? promoCode = null,
        string? promotionId = null
    );
}

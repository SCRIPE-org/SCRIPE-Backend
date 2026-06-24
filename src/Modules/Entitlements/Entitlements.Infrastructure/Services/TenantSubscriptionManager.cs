using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Domain.Entities;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Implements <see cref="ITenantSubscriptionManager"/> to allow other modules
/// to assign editions using AstraFlow mediator commands inside the Entitlements module.
/// </summary>
public sealed class TenantSubscriptionManager : ITenantSubscriptionManager
{
    private readonly ISender _mediator;

    public TenantSubscriptionManager(ISender mediator)
    {
        _mediator = mediator;
    }

    public async Task<Result<string>> AssignEditionAsync(
        string tenantId,
        string editionId,
        string? subscriptionType,
        DateTime? endDate,
        string currency,
        bool skipPayment,
        decimal? negotiatedAmount,
        string? negotiatedCurrency,
        CancellationToken ct = default)
    {
        SubscriptionType? type = null;
        if (!string.IsNullOrWhiteSpace(subscriptionType))
        {
            if (!Enum.TryParse<SubscriptionType>(subscriptionType, true, out var parsedType))
            {
                return Error.Validation($"Invalid subscription type: {subscriptionType}");
            }
            type = parsedType;
        }

        if (!Enum.TryParse<Currency>(currency, true, out Currency parsedCurrency))
        {
            return Error.Validation($"Invalid currency: {currency}");
        }

        return await _mediator.Send(
            new AssignEditionCommand(
                TenantId: tenantId,
                EditionId: editionId,
                Type: type,
                EndDate: endDate,
                Currency: parsedCurrency,
                SkipPayment: skipPayment,
                NegotiatedAmount: negotiatedAmount,
                NegotiatedCurrency: negotiatedCurrency
            ), ct);
    }
}

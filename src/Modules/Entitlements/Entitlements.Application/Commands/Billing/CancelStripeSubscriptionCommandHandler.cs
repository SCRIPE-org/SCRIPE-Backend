using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Cancels a tenant's Stripe subscription.
/// If immediately = true: cancel now, set status to Canceled.
/// If immediately = false: Stripe will cancel at end of current billing period.
/// </summary>
public sealed class CancelStripeSubscriptionCommandHandler
    : ICommandHandler<CancelStripeSubscriptionCommand>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<CancelStripeSubscriptionCommandHandler> _logger;

    public CancelStripeSubscriptionCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<CancelStripeSubscriptionCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> Handle(
        CancelStripeSubscriptionCommand request,
        CancellationToken ct)
    {
        var tenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantId == null)
            return Result.Failure(
                Error.Validation("Billing.InvalidTenantId", "Invalid tenant ID"));

        // Find subscription with a Stripe subscription ID
        var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId.Value, ct);
        var subscription = allSubs
            .FirstOrDefault(s =>
                !string.IsNullOrEmpty(s.StripeSubscriptionId)
                && !s.IsDeleted
                && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing));

        if (subscription == null)
        {
            return Result.Failure(
                Error.NotFound("Billing.NoStripeSubscription",
                    "No active Stripe subscription found for this tenant."));
        }

        // Call payment gateway to cancel
        var success = await _paymentGateway.CancelSubscriptionAsync(
            subscription.StripeSubscriptionId!, request.Immediately, ct);

        if (!success)
        {
            return Result.Failure(
                Error.Problem("Billing.CancelFailed",
                    "Failed to cancel Stripe subscription. Check gateway logs."));
        }

        // If immediate, update our local status
        if (request.Immediately)
        {
            subscription.Status = SubscriptionStatus.Canceled;
            subscription.EndDate = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);
        }

        _logger.LogInformation(
            "Stripe subscription {StripeSubId} canceled for Tenant {TenantId} (immediate: {Immediately})",
            subscription.StripeSubscriptionId, tenantId.Value, request.Immediately);

        return Result.Success();
    }
}

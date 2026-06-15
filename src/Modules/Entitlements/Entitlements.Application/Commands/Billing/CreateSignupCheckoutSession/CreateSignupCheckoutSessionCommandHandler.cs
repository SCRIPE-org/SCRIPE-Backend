using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;

/// <summary>
/// Handles <see cref="CreateSignupCheckoutSessionCommand"/>.
///
/// Flow:
///   1. Decrypt the EditionId to a Guid.
///   2. Resolve the price for the requested currency + billing cycle.
///   3. Persist a new PendingSignupSession (Status = "Pending").
///   4. Create the Stripe Checkout session via IStripeCheckoutService.
///   5. Update the session with the returned Stripe SessionId.
///   6. Return the hosted Checkout URL.
/// </summary>
public sealed class CreateSignupCheckoutSessionCommandHandler
    : IRequestHandler<CreateSignupCheckoutSessionCommand, Result<string>>
{
    private readonly IPendingSignupSessionRepository _sessionRepo;
    private readonly IEditionPriceRepository _editionPriceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStripeCheckoutService _stripeCheckout;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<CreateSignupCheckoutSessionCommandHandler> _logger;

    public CreateSignupCheckoutSessionCommandHandler(
        IPendingSignupSessionRepository sessionRepo,
        IEditionPriceRepository editionPriceRepo,
        IIdEncryptionService idEncryption,
        IStripeCheckoutService stripeCheckout,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<CreateSignupCheckoutSessionCommandHandler> logger)
    {
        _sessionRepo = sessionRepo;
        _editionPriceRepo = editionPriceRepo;
        _idEncryption = idEncryption;
        _stripeCheckout = stripeCheckout;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        CreateSignupCheckoutSessionCommand request,
        CancellationToken ct)
    {
        // ── 1. Decrypt EditionId ──────────────────────────────────────────────
        var editionId = _idEncryption.TryDecrypt(request.EditionId);
        if (editionId is null)
            return Error.Validation("Billing.InvalidEditionId", "The provided edition ID is invalid.");

        // ── 2. Parse BillingCycle ─────────────────────────────────────────────
        if (!Enum.TryParse<BillingCycle>(request.BillingCycle, ignoreCase: true, out var billingCycle))
            return Error.Validation(
                "Billing.InvalidBillingCycle",
                "BillingCycle must be one of: Monthly, Yearly, Lifetime.");

        // ── 3. Parse Currency ─────────────────────────────────────────────────
        if (!Enum.TryParse<Currency>(request.Currency, ignoreCase: true, out var currency))
            return Error.Validation("Billing.InvalidCurrency", $"Currency '{request.Currency}' is not supported.");

        // ── 4. Resolve price ──────────────────────────────────────────────────
        var editionPrice = await _editionPriceRepo.GetAsync(editionId.Value, currency, billingCycle, ct);
        if (editionPrice is null)
            return Error.NotFound(
                "Billing.PriceNotFound",
                $"No price configured for the selected edition, currency ({request.Currency}), and billing cycle ({request.BillingCycle}).");

        // ── 5. Persist PendingSignupSession (no SessionId yet) ────────────────
        var session = new PendingSignupSession
        {
            Id = Guid.NewGuid(),
            SessionId = string.Empty, // will be updated after Stripe responds
            EditionId = request.EditionId,
            BillingCycle = request.BillingCycle,
            Currency = request.Currency,
            ContactEmail = request.ContactEmail.Trim().ToLowerInvariant(),
            CompanyName = request.CompanyName?.Trim(),
            Status = "Pending",
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            IsActive = true,
        };

        await _sessionRepo.AddAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // ── 6. Create Stripe Checkout session ─────────────────────────────────
        StripeCheckoutResult checkoutResult;
        try
        {
            checkoutResult = await _stripeCheckout.CreateCheckoutSessionAsync(
                editionId: request.EditionId,
                billingCycle: request.BillingCycle,
                currency: request.Currency,
                amount: editionPrice.Amount,
                contactEmail: session.ContactEmail,
                companyName: session.CompanyName,
                successUrl: request.SuccessUrl,
                cancelUrl: request.CancelUrl,
                pendingSessionId: session.Id.ToString(),
                ct: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to create Stripe Checkout session for PendingSignupSession {SessionId}",
                session.Id);
            return Error.Problem(
                "Billing.StripeError",
                "Unable to initiate the payment session. Please try again.");
        }

        // ── 7. Update session with Stripe SessionId ───────────────────────────
        session.SessionId = checkoutResult.SessionId;
        _sessionRepo.Update(session);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Stripe Checkout session created. PendingSessionId={PendingId}, StripeSessionId={StripeId}",
            session.Id, checkoutResult.SessionId);

        return checkoutResult.CheckoutUrl;
    }
}

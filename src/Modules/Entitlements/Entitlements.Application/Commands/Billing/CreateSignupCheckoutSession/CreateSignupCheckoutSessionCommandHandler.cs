using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Application.RowLevelSecurity;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;

/// <summary>
/// Creates a server-authoritative Stripe Checkout session for direct public signup.
/// </summary>
public sealed class CreateSignupCheckoutSessionCommandHandler
    : IRequestHandler<
        CreateSignupCheckoutSessionCommand,
        Result<CreateSignupCheckoutSessionResponse>
    >
{
    private readonly IPendingSignupSessionRepository _sessionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEditionPriceRepository _editionPriceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly SignupSettings _signupSettings;
    private readonly BrandingSettings _brandingSettings;
    private readonly ILogger<CreateSignupCheckoutSessionCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _rlsElevation;

    public CreateSignupCheckoutSessionCommandHandler(
        IPendingSignupSessionRepository sessionRepo,
        IEditionRepository editionRepo,
        IEditionPriceRepository editionPriceRepo,
        IIdEncryptionService idEncryption,
        IPaymentGatewayResolver gatewayResolver,
        IEntitlementsUnitOfWork unitOfWork,
        IOptions<SignupSettings> signupSettings,
        IOptions<BrandingSettings> brandingSettings,
        ILogger<CreateSignupCheckoutSessionCommandHandler> logger,
        ICurrentUser? currentUser = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _sessionRepo = sessionRepo;
        _editionRepo = editionRepo;
        _editionPriceRepo = editionPriceRepo;
        _idEncryption = idEncryption;
        _gatewayResolver = gatewayResolver;
        _unitOfWork = unitOfWork;
        _signupSettings = signupSettings.Value;
        _brandingSettings = brandingSettings.Value;
        _logger = logger;
        _currentUser = currentUser;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<CreateSignupCheckoutSessionResponse>> Handle(
        CreateSignupCheckoutSessionCommand request,
        CancellationToken ct
    )
    {
        // PendingSignupSession is PlatformOnly under DB-RLS; elevate strictly for anonymous
        // direct-signup checkout session creation.
        using var rlsScope =
            _currentUser?.IsAuthenticated == true
                ? null
                : _rlsElevation?.Begin(
                    RlsElevationReason.PreAuthLookup,
                    "CreateSignupCheckoutSessionCommandHandler.Handle"
                );
        var editionId = _idEncryption.TryDecrypt(request.EditionId);
        if (editionId is null)
            return Error.Validation(
                "Billing.InvalidEditionId",
                "The provided edition ID is invalid."
            );

        var edition = await _editionRepo.GetByIdAsync(editionId.Value, ct);
        if (edition is null || edition.IsDeleted || edition.IsRetired || !edition.IsActive)
            return Error.NotFound(
                "Billing.EditionNotFound",
                "The selected edition is not available."
            );

        if (edition.IsInternal)
            return Error.Forbidden(
                Core.Application.Localization.ErrorCodes.Forbidden,
                "Internal company editions are not available for signup checkout."
            );

        if (!edition.IsSelfServiceEnabled || edition.IsContactSalesOnly)
            return Error.Validation(
                "Billing.SelfServiceUnavailable",
                "The selected edition is not available for self-service checkout."
            );

        if (
            !Enum.TryParse<BillingCycle>(
                request.BillingCycle,
                ignoreCase: true,
                out var billingCycle
            )
        )
            return Error.Validation(
                "Billing.InvalidBillingCycle",
                "BillingCycle must be one of: Monthly, Yearly, Lifetime."
            );

        var subscriptionType = ToSubscriptionType(billingCycle);
        var billingError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
            edition,
            subscriptionType
        );
        if (billingError is not null)
            return billingError;

        var normalizedCurrency = request.Currency.Trim().ToUpperInvariant();
        if (!Enum.TryParse<Currency>(normalizedCurrency, ignoreCase: true, out var currency))
            return Error.Validation(
                "Billing.InvalidCurrency",
                $"Currency '{request.Currency}' is not supported."
            );

        var editionPrice = await _editionPriceRepo.GetAsync(
            editionId.Value,
            currency,
            billingCycle,
            ct
        );
        if (editionPrice is null)
            return Error.NotFound(
                "Billing.PriceNotFound",
                $"No price configured for the selected edition, currency ({normalizedCurrency}), and billing cycle ({billingCycle})."
            );

        var frontendBaseUrl = NormalizeFrontendBaseUrl(_signupSettings.FrontendBaseUrl);
        if (frontendBaseUrl is null)
            return Error.Problem(
                "Billing.InvalidFrontendBaseUrl",
                "Signup frontend URL is not configured correctly."
            );

        var normalizedEmail = request.ContactEmail.Trim().ToLowerInvariant();
        IPaymentGateway gateway;
        try
        {
            gateway = _gatewayResolver.Resolve(_gatewayResolver.DefaultGatewayType);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            _logger.LogError(
                ex,
                "Default payment gateway was unavailable for direct signup checkout. Gateway={Gateway}",
                _gatewayResolver.DefaultGatewayType
            );

            return Error.Problem(
                "Billing.PaymentGatewayUnavailable",
                "Unable to initiate the payment session. Please contact support."
            );
        }

        PendingSignupSession session;
        var isReplay = false;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var deterministicSessionId = CreateDeterministicGuid(
                "signup-checkout",
                request.IdempotencyKey.Trim()
            );
            var existingSession = await _sessionRepo.GetByIdAsync(deterministicSessionId, ct);
            if (existingSession is not null)
            {
                var matchesPayload =
                    string.Equals(
                        existingSession.EditionId,
                        request.EditionId,
                        StringComparison.Ordinal
                    )
                    && string.Equals(
                        existingSession.BillingCycle,
                        billingCycle.ToString(),
                        StringComparison.OrdinalIgnoreCase
                    )
                    && string.Equals(
                        existingSession.Currency,
                        normalizedCurrency,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && string.Equals(
                        existingSession.ContactEmail,
                        normalizedEmail,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && string.Equals(
                        existingSession.CompanyName ?? string.Empty,
                        request.CompanyName?.Trim() ?? string.Empty,
                        StringComparison.Ordinal
                    );

                if (!matchesPayload)
                {
                    return Error.Conflict(
                        Core.Application.Localization.ErrorCodes.OperationConflict,
                        "Idempotency-Key has already been used with a different signup checkout payload."
                    );
                }

                session = existingSession;
                isReplay = true;
            }
            else
            {
                session = new PendingSignupSession
                {
                    Id = deterministicSessionId,
                    SessionId = string.Empty,
                    PaymentGateway = gateway.GatewayName,
                    EditionId = request.EditionId,
                    BillingCycle = billingCycle.ToString(),
                    Currency = normalizedCurrency,
                    ContactEmail = normalizedEmail,
                    CompanyName = request.CompanyName?.Trim(),
                    Status = "Pending",
                    ExpiresAt = DateTime.UtcNow.AddHours(
                        Math.Max(1, _signupSettings.PendingTtlHours)
                    ),
                    IsActive = true,
                };

                await _sessionRepo.AddAsync(session, ct);
                try
                {
                    await _unitOfWork.SaveChangesAsync(ct);
                }
                catch (Exception)
                {
                    var racedSession = await _sessionRepo.GetByIdAsync(deterministicSessionId, ct);
                    if (racedSession is null)
                        throw;

                    var matchesPayload =
                        string.Equals(
                            racedSession.EditionId,
                            request.EditionId,
                            StringComparison.Ordinal
                        )
                        && string.Equals(
                            racedSession.BillingCycle,
                            billingCycle.ToString(),
                            StringComparison.OrdinalIgnoreCase
                        )
                        && string.Equals(
                            racedSession.Currency,
                            normalizedCurrency,
                            StringComparison.OrdinalIgnoreCase
                        )
                        && string.Equals(
                            racedSession.ContactEmail,
                            normalizedEmail,
                            StringComparison.OrdinalIgnoreCase
                        )
                        && string.Equals(
                            racedSession.CompanyName ?? string.Empty,
                            request.CompanyName?.Trim() ?? string.Empty,
                            StringComparison.Ordinal
                        );

                    if (!matchesPayload)
                    {
                        return Error.Conflict(
                            Core.Application.Localization.ErrorCodes.OperationConflict,
                            "Idempotency-Key has already been used with a different signup checkout payload."
                        );
                    }

                    session = racedSession;
                    isReplay = true;
                }
            }
        }
        else
        {
            session = new PendingSignupSession
            {
                Id = Guid.NewGuid(),
                SessionId = string.Empty,
                PaymentGateway = gateway.GatewayName,
                EditionId = request.EditionId,
                BillingCycle = billingCycle.ToString(),
                Currency = normalizedCurrency,
                ContactEmail = normalizedEmail,
                CompanyName = request.CompanyName?.Trim(),
                Status = "Pending",
                ExpiresAt = DateTime.UtcNow.AddHours(Math.Max(1, _signupSettings.PendingTtlHours)),
                IsActive = true,
            };

            await _sessionRepo.AddAsync(session, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        CheckoutSessionResult checkoutResult;
        try
        {
            var prefix = string.IsNullOrWhiteSpace(_brandingSettings.MetricsPrefix)
                ? "scripe"
                : _brandingSettings.MetricsPrefix.Trim();
            var checkoutRequest = new CheckoutRequest
            {
                TenantId = Guid.Empty,
                EditionId = editionId.Value,
                SubscriptionId = session.Id,
                EditionName = edition.DisplayNameEn ?? edition.Name,
                AmountInSmallestUnit = CurrencyHelper.ToSmallestUnit(
                    editionPrice.Amount,
                    normalizedCurrency
                ),
                Currency = normalizedCurrency.ToLowerInvariant(),
                BillingInterval = ToBillingInterval(billingCycle),
                CustomerEmail = session.ContactEmail,
                CustomerName = session.CompanyName ?? session.ContactEmail,
                SuccessUrl =
                    $"{frontendBaseUrl}/signup/complete?session_id={{CHECKOUT_SESSION_ID}}",
                CancelUrl = $"{frontendBaseUrl}/signup",
                IdempotencyKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    ? request.IdempotencyKey.Trim()
                    : $"direct-signup-{session.Id:N}",
                Metadata = new Dictionary<string, string>
                {
                    [StripeMetadataKeys.CheckoutFlow(prefix)] = StripeMetadataKeys.DirectSignupFlow,
                    [StripeMetadataKeys.PendingSignupSessionId(prefix)] = session.Id.ToString(),
                    [StripeMetadataKeys.EditionId(prefix)] = request.EditionId,
                    [StripeMetadataKeys.BillingCycle(prefix)] = billingCycle.ToString(),
                    [StripeMetadataKeys.Currency(prefix)] = normalizedCurrency,
                    ["payment_gateway"] = gateway.GatewayName,
                },
            };

            checkoutResult = await gateway.CreateCheckoutSessionAsync(checkoutRequest, ct);
        }
        catch (Exception ex)
        {
            session.Status = "Failed";
            session.Notes = $"{gateway.GatewayName} checkout creation failed before redirect.";
            _sessionRepo.Update(session);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogError(
                ex,
                "Failed to create direct signup checkout session. PendingSessionId={PendingSessionId}, Gateway={Gateway}",
                session.Id,
                gateway.GatewayName
            );

            return Error.Problem(
                "Billing.PaymentGatewayError",
                "Unable to initiate the payment session. Please try again."
            );
        }

        session.SessionId = checkoutResult.SessionId;
        session.Status = "CheckoutCreated";
        _sessionRepo.Update(session);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Direct signup checkout session created. PendingSessionId={PendingSessionId}, Gateway={Gateway}, GatewaySessionId={GatewaySessionId}",
            session.Id,
            gateway.GatewayName,
            checkoutResult.SessionId
        );

        var response = new CreateSignupCheckoutSessionResponse(
            checkoutResult.Url,
            checkoutResult.SessionId
        );

        return isReplay ? Result.Replay(response) : response;
    }

    private static SubscriptionType ToSubscriptionType(BillingCycle billingCycle) =>
        billingCycle switch
        {
            BillingCycle.Monthly => SubscriptionType.Monthly,
            BillingCycle.Yearly => SubscriptionType.Yearly,
            BillingCycle.Lifetime => SubscriptionType.Lifetime,
            _ => SubscriptionType.Monthly,
        };

    private static string ToBillingInterval(BillingCycle billingCycle) =>
        billingCycle switch
        {
            BillingCycle.Monthly => "month",
            BillingCycle.Yearly => "year",
            BillingCycle.Lifetime => "lifetime",
            _ => "month",
        };

    private static string? NormalizeFrontendBaseUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return null;

        if (uri.Scheme is not ("http" or "https"))
            return null;

        return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
    }

    private static Guid CreateDeterministicGuid(string scope, string idempotencyKey)
    {
        var input = $"{scope}:{idempotencyKey}";
        var hash = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(input)
        );
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Exceptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Creates a Stripe Connect Express account for a tenant and returns an onboarding URL.
/// Catches StripeConnectException (the application-level wrapper around StripeException)
/// to return proper Result.Fail with localized messages — never leaking stack traces (OWASP A07).
/// </summary>
public sealed class CreateConnectAccountCommandHandler
    : IRequestHandler<CreateConnectAccountCommand, Result<ConnectAccountResult>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<CreateConnectAccountCommandHandler> _logger;

    public CreateConnectAccountCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<CreateConnectAccountCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
    }

    public async Task<Result<ConnectAccountResult>> Handle(
        CreateConnectAccountCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (tenantInfo == null)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["stripeConnect.tenantNotFound"]);
        if (tenantInfo.IsInternal)
            return Error.Forbidden(
                "connect.internalTenantNotEligible",
                _localizer["stripeConnect.internalTenantNotEligible"]
            );

        // Idempotency: check if account already exists
        var existing = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (existing != null)
        {
            if (existing.IsFullyOnboarded)
                return Error.Conflict(_localizer["stripeConnect.alreadyOnboarded"]);

            // Account exists but onboarding incomplete — generate new link
            try
            {
                var refreshUrl = await _connectService.CreateOnboardingLinkAsync(
                    existing.StripeAccountId,
                    ct
                );
                return new ConnectAccountResult(
                    _idEncryption.Encrypt(existing.Id),
                    refreshUrl,
                    existing.OnboardingStatus.ToString()
                );
            }
            catch (StripeConnectException ex)
            {
                _logger.LogError(
                    ex,
                    "Stripe Connect error refreshing onboarding link for {StripeAccountId}: {ErrorCode}",
                    existing.StripeAccountId,
                    ex.ErrorCode
                );
                return Error.Problem(_localizer["stripeConnect.apiError"]);
            }
        }

        try
        {
            // 1. Create Stripe Express account via abstraction
            var payoutDelay = _connectService.GetPayoutDelayDays();
            var result = await _connectService.CreateExpressAccountAsync(tenantId, payoutDelay, ct);

            // 2. Save to database
            var entity = new TenantStripeAccount
            {
                TenantId = tenantId,
                StripeAccountId = result.StripeAccountId,
                AccountType = StripeAccountType.Express,
                OnboardingStatus = ConnectOnboardingStatus.Pending,
                PayoutDelayDays = payoutDelay,
                DefaultCurrency = result.DefaultCurrency,
                Country = result.Country,
            };

            await _accountRepo.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Created Stripe Connect account {StripeAccountId} for Tenant {TenantId}",
                result.StripeAccountId,
                tenantId
            );

            // 3. Generate onboarding link
            var onboardingUrl = await _connectService.CreateOnboardingLinkAsync(
                result.StripeAccountId,
                ct
            );

            return new ConnectAccountResult(
                _idEncryption.Encrypt(entity.Id),
                onboardingUrl,
                ConnectOnboardingStatus.Pending.ToString()
            );
        }
        catch (StripeConnectException ex)
        {
            _logger.LogError(
                ex,
                "Stripe Connect error creating account for Tenant {TenantId}: {ErrorCode}",
                tenantId,
                ex.ErrorCode
            );

            // Return user-friendly, localized error — never leak Stripe internals
            var userMessage = ex.ErrorCode switch
            {
                "account_invalid" => _localizer["stripeConnect.accountInvalid"],
                "platform_not_connected" => _localizer["stripeConnect.platformNotConnected"],
                _ => _localizer["stripeConnect.apiError"],
            };

            return Error.Problem(userMessage);
        }
    }
}

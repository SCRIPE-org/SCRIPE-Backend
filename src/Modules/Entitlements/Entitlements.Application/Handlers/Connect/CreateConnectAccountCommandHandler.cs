using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Creates a Stripe Connect Express account for a tenant and returns an onboarding URL.
/// </summary>
public sealed class CreateConnectAccountCommandHandler
    : ICommandHandler<CreateConnectAccountCommand, ConnectAccountResult>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<CreateConnectAccountCommandHandler> _logger;

    public CreateConnectAccountCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<CreateConnectAccountCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<ConnectAccountResult>> Handle(
        CreateConnectAccountCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation("Invalid tenant ID.");

        // Idempotency: check if account already exists
        var existing = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (existing != null)
        {
            if (existing.IsFullyOnboarded)
                return Error.Conflict("Tenant already has a fully onboarded Stripe Connect account.");

            // Account exists but onboarding incomplete — generate new link
            var refreshUrl = await _connectService.CreateOnboardingLinkAsync(existing.StripeAccountId, ct);
            return new ConnectAccountResult(
                _idEncryption.Encrypt(existing.Id),
                refreshUrl,
                existing.OnboardingStatus.ToString()
            );
        }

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
            Country = result.Country
        };

        await _accountRepo.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created Stripe Connect account {StripeAccountId} for Tenant {TenantId}",
            result.StripeAccountId, tenantId
        );

        // 3. Generate onboarding link
        var onboardingUrl = await _connectService.CreateOnboardingLinkAsync(result.StripeAccountId, ct);

        return new ConnectAccountResult(
            _idEncryption.Encrypt(entity.Id),
            onboardingUrl,
            ConnectOnboardingStatus.Pending.ToString()
        );
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Generates a fresh onboarding link for a tenant whose link has expired.
/// </summary>
public sealed class RefreshOnboardingLinkCommandHandler
    : ICommandHandler<RefreshOnboardingLinkCommand, string>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<RefreshOnboardingLinkCommandHandler> _logger;

    public RefreshOnboardingLinkCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        ILogger<RefreshOnboardingLinkCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        RefreshOnboardingLinkCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation("Invalid tenant ID.");

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound("Stripe Connect account not found for this tenant.");

        if (account.IsFullyOnboarded)
            return Error.Conflict("Account is already fully onboarded.");

        var url = await _connectService.CreateOnboardingLinkAsync(account.StripeAccountId, ct);

        _logger.LogInformation(
            "Refreshed onboarding link for Stripe account {StripeAccountId} (Tenant {TenantId})",
            account.StripeAccountId, tenantId
        );

        return url;
    }
}

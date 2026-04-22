using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands;
using Entitlements.Application.Exceptions;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Generates a fresh onboarding link for a tenant whose link has expired.
/// Catches StripeConnectException to return proper Result.Fail (OWASP A07).
/// </summary>
public sealed class RefreshOnboardingLinkCommandHandler
    : ICommandHandler<RefreshOnboardingLinkCommand, string>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;
    private readonly ILogger<RefreshOnboardingLinkCommandHandler> _logger;

    public RefreshOnboardingLinkCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ILogger<RefreshOnboardingLinkCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        RefreshOnboardingLinkCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        if (account.IsFullyOnboarded)
            return Error.Conflict(_localizer["stripeConnect.alreadyOnboarded"]);

        try
        {
            var url = await _connectService.CreateOnboardingLinkAsync(account.StripeAccountId, ct);

            _logger.LogInformation(
                "Refreshed onboarding link for Stripe account {StripeAccountId} (Tenant {TenantId})",
                account.StripeAccountId, tenantId
            );

            return url;
        }
        catch (StripeConnectException ex)
        {
            _logger.LogError(ex,
                "Stripe Connect error refreshing onboarding link for {StripeAccountId}: {ErrorCode}",
                account.StripeAccountId, ex.ErrorCode);
            return Error.Problem(_localizer["stripeConnect.apiError"]);
        }
    }
}



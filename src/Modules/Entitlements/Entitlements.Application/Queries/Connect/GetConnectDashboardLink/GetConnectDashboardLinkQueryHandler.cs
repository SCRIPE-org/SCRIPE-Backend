using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Exceptions;
using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Connect.GetConnectDashboardLink;

/// <summary>
/// Returns the Stripe Express dashboard login link for a tenant.
/// Catches StripeConnectException to return localized errors (OWASP A07).
/// </summary>
public sealed class GetConnectDashboardLinkQueryHandler
    : IRequestHandler<GetConnectDashboardLinkQuery, Result<string>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;

    public GetConnectDashboardLinkQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<string>> Handle(
        GetConnectDashboardLinkQuery request,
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

        var account = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        if (!account.IsFullyOnboarded)
            return Error.Conflict(_localizer["stripeConnect.notFullyOnboarded"]);

        try
        {
            var url = await _connectService.CreateDashboardLoginLinkAsync(
                account.StripeAccountId,
                ct
            );
            return url;
        }
        catch (StripeConnectException)
        {
            return Error.Problem(_localizer["stripeConnect.apiError"]);
        }
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

/// <summary>
/// Updates per-tenant commission rate override.
/// Null rate = clear override (fall through to edition/global default).
/// </summary>
public sealed class UpdateTenantCommissionRateCommandHandler
    : IRequestHandler<UpdateTenantCommissionRateCommand, Result>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<UpdateTenantCommissionRateCommandHandler> _logger;

    public UpdateTenantCommissionRateCommandHandler(
        ITenantStripeAccountRepository accountRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<UpdateTenantCommissionRateCommandHandler> logger
    )
    {
        _accountRepo = accountRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
    }

    public async Task<Result> Handle(
        UpdateTenantCommissionRateCommand request,
        CancellationToken ct
    )
    {
        if (request.Rate.HasValue && (request.Rate.Value < 0 || request.Rate.Value > 1))
            return Error.Validation(_localizer["stripeConnect.commissionRateOutOfRange"]);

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

        // Use tracked query for mutation (base GetByIdAsync does NOT use AsNoTracking)
        var existing = await _accountRepo.GetByTenantIdAsync(tenantId, ct);
        if (existing == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        // Re-fetch with tracking via base GetByIdAsync
        var account = await _accountRepo.GetByIdAsync(existing.Id, ct);
        if (account == null)
            return Error.NotFound(_localizer["stripeConnect.accountNotFound"]);

        account.CommissionRate = request.Rate;
        _accountRepo.Update(account);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Updated commission rate for Tenant {TenantId} to {Rate}",
            tenantId,
            request.Rate?.ToString("P2") ?? "default (cleared override)"
        );

        return Result.Success();
    }
}

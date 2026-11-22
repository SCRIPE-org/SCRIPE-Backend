using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Updates the platform-wide global commission rate stored in the DB singleton.
/// Rate is applied to all tenants without a per-account override.
///
/// SECURITY: Requires commissions.configure permission (enforced at controller level).
/// VALIDATION: Rate must be 0.00–0.50 (0%–50%) — validated by UpdateGlobalCommissionRateCommandValidator.
/// </summary>
public sealed class UpdateGlobalCommissionRateCommandHandler
    : IRequestHandler<UpdateGlobalCommissionRateCommand, Result>
{
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _localizer;
    private readonly ILogger<UpdateGlobalCommissionRateCommandHandler> _logger;

    public UpdateGlobalCommissionRateCommandHandler(
        IConnectPlatformSettingsRepository settingsRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<UpdateGlobalCommissionRateCommandHandler> logger
    )
    {
        _settingsRepo = settingsRepo;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(
        UpdateGlobalCommissionRateCommand request,
        CancellationToken ct
    )
    {
        // Validation is in UpdateGlobalCommissionRateCommandValidator
        // but guard here too (defense in depth)
        if (request.Rate < 0m || request.Rate > 0.5m)
            return Error.Validation(_localizer["stripeConnect.globalCommissionRateOutOfRange"]);

        var settings = await _settingsRepo.GetAsync(ct);

        if (settings == null)
        {
            // Self-heal: singleton was somehow deleted — recreate it
            _logger.LogWarning(
                "ConnectPlatformSettings singleton was missing — recreating with rate {Rate}",
                request.Rate
            );
            settings = new ConnectPlatformSettings
            {
                Id = ConnectPlatformSettings.SingletonId,
                GlobalCommissionRate = request.Rate,
                DefaultPayoutDelayDays = 7,
                ConnectEnabled = true,
            };
            await _settingsRepo.AddAsync(settings, ct);
        }
        else
        {
            var previousRate = settings.GlobalCommissionRate;
            settings.GlobalCommissionRate = request.Rate;
            _settingsRepo.Update(settings);

            _logger.LogInformation(
                "Global commission rate changed from {OldRate:P0} to {NewRate:P0}",
                previousRate,
                request.Rate
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

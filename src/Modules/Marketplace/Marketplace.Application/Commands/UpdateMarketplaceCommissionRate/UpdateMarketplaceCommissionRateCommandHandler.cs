using AstraFlow.Mediator;
using Core.Application.Common;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;

/// <summary>
/// Updates the platform-wide global marketplace commission rate stored in the DB singleton.
/// Rate is applied to developers without a per-edition or per-developer override.
///
/// SECURITY: Requires marketplacesettings.manage permission (enforced at controller level).
/// VALIDATION: Rate must be 0.00-0.50 (0%-50%) -- validated by
/// UpdateMarketplaceCommissionRateCommandValidator.
/// </summary>
public sealed class UpdateMarketplaceCommissionRateCommandHandler
    : IRequestHandler<UpdateMarketplaceCommissionRateCommand, Result>
{
    private readonly IMarketplaceCommissionSettingsRepository _settingsRepo;
    private readonly IMarketplaceUnitOfWork _unitOfWork;
    private readonly ILogger<UpdateMarketplaceCommissionRateCommandHandler> _logger;

    public UpdateMarketplaceCommissionRateCommandHandler(
        IMarketplaceCommissionSettingsRepository settingsRepo,
        IMarketplaceUnitOfWork unitOfWork,
        ILogger<UpdateMarketplaceCommissionRateCommandHandler> logger
    )
    {
        _settingsRepo = settingsRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result> Handle(
        UpdateMarketplaceCommissionRateCommand request,
        CancellationToken ct
    )
    {
        // Defense in depth, in addition to the validator.
        if (request.Rate < 0m || request.Rate > 0.5m)
            return Result.Failure(
                Error.Validation("Marketplace commission rate must be between 0% and 50%.")
            );

        var settings = await _settingsRepo.GetAsync(ct);

        if (settings is null)
        {
            // Self-heal: singleton was somehow deleted -- recreate it.
            _logger.LogWarning(
                "MarketplaceCommissionSettings singleton was missing -- recreating with rate {Rate}",
                request.Rate
            );
            settings = new MarketplaceCommissionSettings
            {
                Id = MarketplaceCommissionSettings.SingletonId,
                GlobalCommissionRate = request.Rate,
            };
            await _settingsRepo.AddAsync(settings, ct);
        }
        else
        {
            var previousRate = settings.GlobalCommissionRate;
            settings.GlobalCommissionRate = request.Rate;
            _settingsRepo.Update(settings);

            _logger.LogInformation(
                "Marketplace global commission rate changed from {OldRate:P0} to {NewRate:P0}",
                previousRate,
                request.Rate
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

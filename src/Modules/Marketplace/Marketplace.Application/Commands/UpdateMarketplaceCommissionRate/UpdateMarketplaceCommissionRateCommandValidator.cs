using FluentValidation;

namespace Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;

/// <summary>
/// Validates UpdateMarketplaceCommissionRateCommand.
/// Strict bounds on monetary configuration, matching the same cap the analogous
/// Entitlements.Connect global-commission-rate command enforces.
/// </summary>
public sealed class UpdateMarketplaceCommissionRateCommandValidator
    : AbstractValidator<UpdateMarketplaceCommissionRateCommand>
{
    public UpdateMarketplaceCommissionRateCommandValidator()
    {
        RuleFor(x => x.Rate)
            .InclusiveBetween(0m, 0.50m)
            .WithMessage("Marketplace commission rate must be between 0% and 50%.");
    }
}

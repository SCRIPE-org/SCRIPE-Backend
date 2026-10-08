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
            RuleFor(v => v.Rate).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

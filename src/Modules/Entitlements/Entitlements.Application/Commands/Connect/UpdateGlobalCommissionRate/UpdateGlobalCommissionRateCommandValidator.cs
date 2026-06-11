using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Validates UpdateGlobalCommissionRateCommand.
/// PCI DSS: Req 6.5.1 — strict bounds on monetary configuration
/// </summary>
public sealed class UpdateGlobalCommissionRateCommandValidator : AbstractValidator<UpdateGlobalCommissionRateCommand>
{
    public UpdateGlobalCommissionRateCommandValidator()
    {
        RuleFor(x => x.Rate)
            .InclusiveBetween(0m, 0.50m) // Cap global rate at 50% — safety guard
            .WithMessage("Global commission rate must be between 0% and 50%.");
    }
}

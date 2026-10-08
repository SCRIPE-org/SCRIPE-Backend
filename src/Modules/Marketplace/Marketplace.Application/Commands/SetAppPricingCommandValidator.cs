using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for SetAppPricingCommand.
/// </summary>
public sealed class SetAppPricingCommandValidator : AbstractValidator<SetAppPricingCommand>
{
    public SetAppPricingCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
    }
}

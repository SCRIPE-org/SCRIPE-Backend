using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for SetAppPricingCommandValidator.
/// </summary>
public sealed class SetAppPricingCommandValidator : AbstractValidator<SetAppPricingCommand>
{
    public SetAppPricingCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.Model).NotNull();
            RuleFor(v => v.Price).NotEmpty();
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TrialDays).NotEmpty();
        }
}

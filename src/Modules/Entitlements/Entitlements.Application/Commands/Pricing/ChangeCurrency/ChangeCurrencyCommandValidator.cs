using FluentValidation;

namespace Entitlements.Application.Commands.Pricing.ChangeCurrency;

/// <summary>
/// Validator for ChangeCurrencyCommand.
/// </summary>
public sealed class ChangeCurrencyCommandValidator : AbstractValidator<ChangeCurrencyCommand>
{
    public ChangeCurrencyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

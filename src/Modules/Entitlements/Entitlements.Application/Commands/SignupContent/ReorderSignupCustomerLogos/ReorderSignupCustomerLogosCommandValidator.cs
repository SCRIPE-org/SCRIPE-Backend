using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;

/// <summary>
/// Validator for ReorderSignupCustomerLogosCommandValidator.
/// </summary>
public sealed class ReorderSignupCustomerLogosCommandValidator : AbstractValidator<ReorderSignupCustomerLogosCommand>
{
    public ReorderSignupCustomerLogosCommandValidator()
    {
            RuleFor(v => v.OrderedIds).NotNull();
        }
}

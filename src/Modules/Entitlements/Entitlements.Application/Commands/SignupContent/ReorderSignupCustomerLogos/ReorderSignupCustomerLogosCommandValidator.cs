using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupCustomerLogos;

/// <summary>
/// Validator for ReorderSignupCustomerLogosCommand.
/// </summary>
public sealed class ReorderSignupCustomerLogosCommandValidator
    : AbstractValidator<ReorderSignupCustomerLogosCommand>
{
    public ReorderSignupCustomerLogosCommandValidator()
    {
        RuleFor(v => v.OrderedIds).NotEmpty();
    }
}

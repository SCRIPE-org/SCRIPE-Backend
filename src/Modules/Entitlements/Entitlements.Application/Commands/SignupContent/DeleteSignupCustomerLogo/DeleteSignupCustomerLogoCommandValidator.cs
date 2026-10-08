using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupCustomerLogo;

/// <summary>
/// Validator for DeleteSignupCustomerLogoCommandValidator.
/// </summary>
public sealed class DeleteSignupCustomerLogoCommandValidator : AbstractValidator<DeleteSignupCustomerLogoCommand>
{
    public DeleteSignupCustomerLogoCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

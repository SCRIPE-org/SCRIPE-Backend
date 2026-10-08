using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;

/// <summary>
/// Validator for UpdateSignupCustomerLogoCommand.
/// </summary>
public sealed class UpdateSignupCustomerLogoCommandValidator : AbstractValidator<UpdateSignupCustomerLogoCommand>
{
    public UpdateSignupCustomerLogoCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AssetUrl).NotEmpty().MaximumLength(200);
    }
}

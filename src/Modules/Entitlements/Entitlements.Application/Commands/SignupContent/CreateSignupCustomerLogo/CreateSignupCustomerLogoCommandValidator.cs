using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;

/// <summary>
/// Validator for CreateSignupCustomerLogoCommandValidator.
/// </summary>
public sealed class CreateSignupCustomerLogoCommandValidator : AbstractValidator<CreateSignupCustomerLogoCommand>
{
    public CreateSignupCustomerLogoCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AssetUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRealData).NotNull();
        }
}

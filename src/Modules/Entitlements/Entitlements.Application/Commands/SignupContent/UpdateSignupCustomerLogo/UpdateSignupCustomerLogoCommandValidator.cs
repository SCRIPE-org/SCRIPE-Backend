using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;

/// <summary>
/// Validator for UpdateSignupCustomerLogoCommandValidator.
/// </summary>
public sealed class UpdateSignupCustomerLogoCommandValidator : AbstractValidator<UpdateSignupCustomerLogoCommand>
{
    public UpdateSignupCustomerLogoCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AssetUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRealData).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

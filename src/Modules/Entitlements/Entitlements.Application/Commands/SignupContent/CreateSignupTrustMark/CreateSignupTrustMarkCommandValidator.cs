using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;

/// <summary>
/// Validator for CreateSignupTrustMarkCommandValidator.
/// </summary>
public sealed class CreateSignupTrustMarkCommandValidator : AbstractValidator<CreateSignupTrustMarkCommand>
{
    public CreateSignupTrustMarkCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Kind).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconKey).MaximumLength(200);
            RuleFor(v => v.AssetUrl).MaximumLength(200);
            RuleFor(v => v.IsRealData).NotNull();
        }
}

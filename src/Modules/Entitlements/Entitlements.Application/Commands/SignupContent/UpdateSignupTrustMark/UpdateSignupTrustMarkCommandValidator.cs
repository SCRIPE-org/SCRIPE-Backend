using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

/// <summary>
/// Validator for UpdateSignupTrustMarkCommand.
/// </summary>
public sealed class UpdateSignupTrustMarkCommandValidator : AbstractValidator<UpdateSignupTrustMarkCommand>
{
    public UpdateSignupTrustMarkCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Kind).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconKey).MaximumLength(200).When(v => v.IconKey != null);
            RuleFor(v => v.AssetUrl).MaximumLength(200).When(v => v.AssetUrl != null);
    }
}

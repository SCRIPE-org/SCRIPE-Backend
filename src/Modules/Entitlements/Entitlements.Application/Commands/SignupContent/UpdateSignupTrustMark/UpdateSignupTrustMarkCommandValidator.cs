using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

/// <summary>
/// Validator for UpdateSignupTrustMarkCommandValidator.
/// </summary>
public sealed class UpdateSignupTrustMarkCommandValidator : AbstractValidator<UpdateSignupTrustMarkCommand>
{
    public UpdateSignupTrustMarkCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Kind).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconKey).MaximumLength(200);
            RuleFor(v => v.AssetUrl).MaximumLength(200);
            RuleFor(v => v.IsRealData).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

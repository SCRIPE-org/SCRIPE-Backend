using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;

/// <summary>
/// Validator for UpdateSignupWelcomeContentCommandValidator.
/// </summary>
public sealed class UpdateSignupWelcomeContentCommandValidator : AbstractValidator<UpdateSignupWelcomeContentCommand>
{
    public UpdateSignupWelcomeContentCommandValidator()
    {
            RuleFor(v => v.HeadlineEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.HeadlineAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SubcopyEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SubcopyAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CtaLabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CtaLabelAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TrustedByCount).NotEmpty();
            RuleFor(v => v.TrustedByLabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TrustedByLabelAr).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

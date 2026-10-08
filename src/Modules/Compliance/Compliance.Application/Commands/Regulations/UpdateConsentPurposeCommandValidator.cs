using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for UpdateConsentPurposeCommand.
/// </summary>
public sealed class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}

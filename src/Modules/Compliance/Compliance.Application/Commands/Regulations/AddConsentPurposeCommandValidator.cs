using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for AddConsentPurposeCommand.
/// </summary>
public sealed class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
            RuleFor(v => v.RegulationProfileId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}

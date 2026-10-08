using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for AddConsentPurposeCommandValidator.
/// </summary>
public sealed class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
            RuleFor(v => v.RegulationProfileId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}

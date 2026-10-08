using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for RemoveConsentPurposeCommandValidator.
/// </summary>
public sealed class RemoveConsentPurposeCommandValidator : AbstractValidator<RemoveConsentPurposeCommand>
{
    public RemoveConsentPurposeCommandValidator()
    {
            RuleFor(v => v.PurposeId).NotEmpty();
        }
}

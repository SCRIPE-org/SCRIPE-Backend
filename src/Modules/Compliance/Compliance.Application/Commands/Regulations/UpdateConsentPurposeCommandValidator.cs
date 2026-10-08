using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for UpdateConsentPurposeCommandValidator.
/// </summary>
public sealed class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.SortOrder).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

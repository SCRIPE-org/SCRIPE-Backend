using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateCustomFieldCommandValidator.
/// </summary>
public sealed class UpdateCustomFieldCommandValidator : AbstractValidator<UpdateCustomFieldCommand>
{
    public UpdateCustomFieldCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200);
            RuleFor(v => v.PlaceholderEn).MaximumLength(200);
            RuleFor(v => v.PlaceholderAr).MaximumLength(200);
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.Options).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.re-assignment).NotNull();
            RuleFor(v => v.ungrouped).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

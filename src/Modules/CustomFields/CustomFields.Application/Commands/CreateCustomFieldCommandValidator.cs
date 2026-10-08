using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateCustomFieldCommandValidator.
/// </summary>
public sealed class CreateCustomFieldCommandValidator : AbstractValidator<CreateCustomFieldCommand>
{
    public CreateCustomFieldCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200);
            RuleFor(v => v.PlaceholderEn).MaximumLength(200);
            RuleFor(v => v.PlaceholderAr).MaximumLength(200);
            RuleFor(v => v.ValueType).NotNull();
            RuleFor(v => v.IsRequired).NotNull();
            RuleFor(v => v.Options).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.callers).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.any).NotNull();
        }
}

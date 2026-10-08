using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateFieldGroupCommandValidator.
/// </summary>
public sealed class UpdateFieldGroupCommandValidator : AbstractValidator<UpdateFieldGroupCommand>
{
    public UpdateFieldGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

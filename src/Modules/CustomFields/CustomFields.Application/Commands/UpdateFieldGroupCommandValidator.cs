using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateFieldGroupCommand.
/// </summary>
public sealed class UpdateFieldGroupCommandValidator : AbstractValidator<UpdateFieldGroupCommand>
{
    public UpdateFieldGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LabelAr).MaximumLength(200).When(v => v.LabelAr != null);
    }
}

using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for UpdateRegulationCommand.
/// </summary>
public sealed class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Jurisdiction).MaximumLength(200).When(v => v.Jurisdiction != null);
        RuleFor(v => v.DefaultRetentionJson)
            .MaximumLength(200)
            .When(v => v.DefaultRetentionJson != null);
        RuleFor(v => v.ReferenceUrl).MaximumLength(200).When(v => v.ReferenceUrl != null);
    }
}

using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for UpdateRegulationCommandValidator.
/// </summary>
public sealed class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Jurisdiction).MaximumLength(200);
            RuleFor(v => v.DsrDeadlineDays).NotEmpty();
            RuleFor(v => v.DefaultRetentionJson).MaximumLength(200);
            RuleFor(v => v.ReferenceUrl).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

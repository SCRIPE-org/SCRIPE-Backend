using FluentValidation;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Validator for RollbackFieldTypeChangeCommandValidator.
/// </summary>
public sealed class RollbackFieldTypeChangeCommandValidator : AbstractValidator<RollbackFieldTypeChangeCommand>
{
    public RollbackFieldTypeChangeCommandValidator()
    {
            RuleFor(v => v.JobRunId).NotEmpty();
        }
}

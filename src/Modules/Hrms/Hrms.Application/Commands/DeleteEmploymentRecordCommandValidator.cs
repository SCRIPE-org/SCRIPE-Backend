using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteEmploymentRecordCommandValidator.
/// </summary>
public sealed class DeleteEmploymentRecordCommandValidator : AbstractValidator<DeleteEmploymentRecordCommand>
{
    public DeleteEmploymentRecordCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

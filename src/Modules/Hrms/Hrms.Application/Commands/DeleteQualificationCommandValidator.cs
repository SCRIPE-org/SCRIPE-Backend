using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteQualificationCommand.
/// </summary>
public sealed class DeleteQualificationCommandValidator : AbstractValidator<DeleteQualificationCommand>
{
    public DeleteQualificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

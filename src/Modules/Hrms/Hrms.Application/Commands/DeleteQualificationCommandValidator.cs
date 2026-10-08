using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteQualificationCommandValidator.
/// </summary>
public sealed class DeleteQualificationCommandValidator : AbstractValidator<DeleteQualificationCommand>
{
    public DeleteQualificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

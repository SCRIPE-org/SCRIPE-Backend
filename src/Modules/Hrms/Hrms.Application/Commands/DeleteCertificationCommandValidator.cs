using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteCertificationCommandValidator.
/// </summary>
public sealed class DeleteCertificationCommandValidator : AbstractValidator<DeleteCertificationCommand>
{
    public DeleteCertificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}

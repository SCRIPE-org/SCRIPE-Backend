using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteCertificationCommand.
/// </summary>
public sealed class DeleteCertificationCommandValidator : AbstractValidator<DeleteCertificationCommand>
{
    public DeleteCertificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

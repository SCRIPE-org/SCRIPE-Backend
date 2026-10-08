using FluentValidation;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Validator for DeleteRegulationCommandValidator.
/// </summary>
public sealed class DeleteRegulationCommandValidator : AbstractValidator<DeleteRegulationCommand>
{
    public DeleteRegulationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

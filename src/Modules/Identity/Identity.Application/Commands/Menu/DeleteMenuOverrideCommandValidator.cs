using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for DeleteMenuOverrideCommandValidator.
/// </summary>
public sealed class DeleteMenuOverrideCommandValidator : AbstractValidator<DeleteMenuOverrideCommand>
{
    public DeleteMenuOverrideCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

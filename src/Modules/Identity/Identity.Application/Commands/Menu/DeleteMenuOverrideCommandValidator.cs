using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for DeleteMenuOverrideCommand.
/// </summary>
public sealed class DeleteMenuOverrideCommandValidator
    : AbstractValidator<DeleteMenuOverrideCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteMenuOverrideCommandValidator"/> class.
    /// </summary>
    public DeleteMenuOverrideCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

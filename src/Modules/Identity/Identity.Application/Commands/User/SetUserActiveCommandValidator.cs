using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SetUserActiveCommand.
/// </summary>
public sealed class SetUserActiveCommandValidator : AbstractValidator<SetUserActiveCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetUserActiveCommandValidator"/> class.
    /// </summary>
    public SetUserActiveCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

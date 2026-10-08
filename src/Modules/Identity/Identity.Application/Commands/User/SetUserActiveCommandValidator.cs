using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SetUserActiveCommand.
/// </summary>
public sealed class SetUserActiveCommandValidator : AbstractValidator<SetUserActiveCommand>
{
    public SetUserActiveCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

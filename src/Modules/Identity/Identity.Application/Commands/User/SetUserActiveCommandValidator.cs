using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SetAdminActiveCommand.
/// </summary>
public sealed class SetUserActiveCommandValidator : AbstractValidator<SetUserActiveCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetAdminActiveCommandValidator"/> class.
    /// </summary>
    public SetUserActiveCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

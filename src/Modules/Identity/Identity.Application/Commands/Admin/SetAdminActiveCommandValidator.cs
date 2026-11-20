using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SetAdminActiveCommand.
/// </summary>
public sealed class SetAdminActiveCommandValidator : AbstractValidator<SetAdminActiveCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetAdminActiveCommandValidator"/> class.
    /// </summary>
    public SetAdminActiveCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

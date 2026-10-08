using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SetAdminActiveCommand.
/// </summary>
public sealed class SetAdminActiveCommandValidator : AbstractValidator<SetAdminActiveCommand>
{
    public SetAdminActiveCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

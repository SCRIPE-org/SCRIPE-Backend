using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for create role command
/// </summary>
public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required")
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Code is required")
            .MaximumLength(50)
            .Matches("^[A-Za-z_]+$").WithMessage("Code must be letters and underscores only");
    }
}

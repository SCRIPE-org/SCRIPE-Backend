using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for SetUserActiveCommandValidator.
/// </summary>
public sealed class SetUserActiveCommandValidator : AbstractValidator<SetUserActiveCommand>
{
    public SetUserActiveCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }
}

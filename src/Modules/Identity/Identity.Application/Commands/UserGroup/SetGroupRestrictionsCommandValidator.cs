using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for SetGroupRestrictionsCommandValidator.
/// </summary>
public sealed class SetGroupRestrictionsCommandValidator : AbstractValidator<SetGroupRestrictionsCommand>
{
    public SetGroupRestrictionsCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Restrictions).NotNull();
        }
}

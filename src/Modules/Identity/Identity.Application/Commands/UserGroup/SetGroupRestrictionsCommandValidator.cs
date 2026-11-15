using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for SetGroupRestrictionsCommand.
/// </summary>
public sealed class SetGroupRestrictionsCommandValidator
    : AbstractValidator<SetGroupRestrictionsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetGroupRestrictionsCommandValidator"/> class.
    /// </summary>
    public SetGroupRestrictionsCommandValidator()
    {
        RuleFor(v => v.GroupId).NotEmpty();
        RuleFor(v => v.Restrictions).NotNull();
    }
}

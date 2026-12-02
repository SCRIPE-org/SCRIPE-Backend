using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for GrantOperationalScopeCommand.
/// </summary>
public sealed class GrantOperationalScopeCommandValidator
    : AbstractValidator<GrantOperationalScopeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GrantOperationalScopeCommandValidator"/> class.
    /// </summary>
    public GrantOperationalScopeCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.TargetId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

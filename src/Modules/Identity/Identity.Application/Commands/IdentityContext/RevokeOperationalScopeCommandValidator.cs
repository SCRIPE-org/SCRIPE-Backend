using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeOperationalScopeCommand.
/// </summary>
public sealed class RevokeOperationalScopeCommandValidator
    : AbstractValidator<RevokeOperationalScopeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeOperationalScopeCommandValidator"/> class.
    /// </summary>
    public RevokeOperationalScopeCommandValidator()
    {
        RuleFor(v => v.GrantId).NotEmpty();
    }
}

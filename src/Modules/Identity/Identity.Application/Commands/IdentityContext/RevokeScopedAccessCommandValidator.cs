using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeScopedAccessCommand.
/// </summary>
public sealed class RevokeScopedAccessCommandValidator
    : AbstractValidator<RevokeScopedAccessCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeScopedAccessCommandValidator"/> class.
    /// </summary>
    public RevokeScopedAccessCommandValidator()
    {
        RuleFor(v => v.GrantId).NotEmpty();
    }
}

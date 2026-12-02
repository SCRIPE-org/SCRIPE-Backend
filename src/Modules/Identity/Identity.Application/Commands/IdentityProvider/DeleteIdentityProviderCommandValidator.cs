using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for DeleteIdentityProviderCommand.
/// </summary>
public sealed class DeleteIdentityProviderCommandValidator
    : AbstractValidator<DeleteIdentityProviderCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteIdentityProviderCommandValidator"/> class.
    /// </summary>
    public DeleteIdentityProviderCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

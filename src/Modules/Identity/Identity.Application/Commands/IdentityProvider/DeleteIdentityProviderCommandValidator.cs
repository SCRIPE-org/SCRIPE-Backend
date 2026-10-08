using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for DeleteIdentityProviderCommand.
/// </summary>
public sealed class DeleteIdentityProviderCommandValidator : AbstractValidator<DeleteIdentityProviderCommand>
{
    public DeleteIdentityProviderCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

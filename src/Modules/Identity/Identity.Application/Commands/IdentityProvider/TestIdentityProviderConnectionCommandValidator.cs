using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for TestIdentityProviderConnectionCommand.
/// </summary>
public sealed class TestIdentityProviderConnectionCommandValidator : AbstractValidator<TestIdentityProviderConnectionCommand>
{
    public TestIdentityProviderConnectionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}

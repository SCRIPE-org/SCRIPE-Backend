using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for TestIdentityProviderConnectionCommand.
/// </summary>
public sealed class TestIdentityProviderConnectionCommandValidator
    : AbstractValidator<TestIdentityProviderConnectionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestIdentityProviderConnectionCommandValidator"/> class.
    /// </summary>
    public TestIdentityProviderConnectionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

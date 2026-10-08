using FluentValidation;

namespace Plugins.Application.Commands.DeprecatePluginDefinition;

/// <summary>
/// Validator for DeprecatePluginDefinitionCommandValidator.
/// </summary>
public sealed class DeprecatePluginDefinitionCommandValidator : AbstractValidator<DeprecatePluginDefinitionCommand>
{
    public DeprecatePluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

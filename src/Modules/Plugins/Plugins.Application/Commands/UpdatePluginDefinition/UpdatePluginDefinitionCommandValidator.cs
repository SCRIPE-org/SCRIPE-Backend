using FluentValidation;

namespace Plugins.Application.Commands.UpdatePluginDefinition;

/// <summary>
/// Validator for UpdatePluginDefinitionCommand.
/// </summary>
public sealed class UpdatePluginDefinitionCommandValidator
    : AbstractValidator<UpdatePluginDefinitionCommand>
{
    public UpdatePluginDefinitionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}

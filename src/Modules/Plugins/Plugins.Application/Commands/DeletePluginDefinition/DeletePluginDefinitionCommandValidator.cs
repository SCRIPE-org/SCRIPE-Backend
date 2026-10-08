using FluentValidation;

namespace Plugins.Application.Commands.DeletePluginDefinition;

/// <summary>
/// Validator for DeletePluginDefinitionCommandValidator.
/// </summary>
public sealed class DeletePluginDefinitionCommandValidator : AbstractValidator<DeletePluginDefinitionCommand>
{
    public DeletePluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

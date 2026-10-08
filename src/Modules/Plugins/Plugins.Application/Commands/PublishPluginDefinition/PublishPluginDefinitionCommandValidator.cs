using FluentValidation;

namespace Plugins.Application.Commands.PublishPluginDefinition;

/// <summary>
/// Validator for PublishPluginDefinitionCommandValidator.
/// </summary>
public sealed class PublishPluginDefinitionCommandValidator : AbstractValidator<PublishPluginDefinitionCommand>
{
    public PublishPluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}

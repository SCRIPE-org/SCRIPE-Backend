using FluentValidation;

namespace Plugins.Application.Commands.UpdatePluginDefinition;

/// <summary>
/// Validator for UpdatePluginDefinitionCommandValidator.
/// </summary>
public sealed class UpdatePluginDefinitionCommandValidator : AbstractValidator<UpdatePluginDefinitionCommand>
{
    public UpdatePluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.(English).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

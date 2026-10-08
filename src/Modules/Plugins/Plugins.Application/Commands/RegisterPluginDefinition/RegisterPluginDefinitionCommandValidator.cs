using FluentValidation;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

/// <summary>
/// Validator for RegisterPluginDefinitionCommandValidator.
/// </summary>
public sealed class RegisterPluginDefinitionCommandValidator : AbstractValidator<RegisterPluginDefinitionCommand>
{
    public RegisterPluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tier).NotNull();
            RuleFor(v => v.Scope).NotNull();
            RuleFor(v => v.ManifestJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).MaximumLength(200);
            RuleFor(v => v.WorkspaceKey).MaximumLength(200);
            RuleFor(v => v.AssemblyName).MaximumLength(200);
            RuleFor(v => v.EntryPointType).MaximumLength(200);
            RuleFor(v => v.BaseUrl).MaximumLength(200);
            RuleFor(v => v.FrontendUrl).MaximumLength(200);
            RuleFor(v => v.WebhookUrl).MaximumLength(200);
        }
}

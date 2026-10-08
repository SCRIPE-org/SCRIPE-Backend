using FluentValidation;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

/// <summary>
/// Validator for RegisterPluginDefinitionCommand.
/// </summary>
public sealed class RegisterPluginDefinitionCommandValidator : AbstractValidator<RegisterPluginDefinitionCommand>
{
    public RegisterPluginDefinitionCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(2000);
            RuleFor(v => v.DescriptionAr).NotEmpty().MaximumLength(2000);
            RuleFor(v => v.ManifestJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).MaximumLength(200).When(v => v.IconUrl != null);
            RuleFor(v => v.WorkspaceKey).MaximumLength(200).When(v => v.WorkspaceKey != null);
            RuleFor(v => v.AssemblyName).MaximumLength(200).When(v => v.AssemblyName != null);
            RuleFor(v => v.EntryPointType).MaximumLength(200).When(v => v.EntryPointType != null);
            RuleFor(v => v.BaseUrl).MaximumLength(200).When(v => v.BaseUrl != null);
            RuleFor(v => v.FrontendUrl).MaximumLength(200).When(v => v.FrontendUrl != null);
            RuleFor(v => v.WebhookUrl).MaximumLength(200).When(v => v.WebhookUrl != null);
    }
}

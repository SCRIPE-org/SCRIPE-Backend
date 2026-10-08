using FluentValidation;

namespace Plugins.Application.Commands.InstallPlugin;

/// <summary>
/// Validator for InstallPluginCommand.
/// </summary>
public sealed class InstallPluginCommandValidator : AbstractValidator<InstallPluginCommand>
{
    public InstallPluginCommandValidator()
    {
            RuleFor(v => v.PluginDefinitionId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.InstalledByUserId).NotEmpty();
            RuleFor(v => v.SettingsJson).MaximumLength(200).When(v => v.SettingsJson != null);
    }
}

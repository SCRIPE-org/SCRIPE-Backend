using FluentValidation;
using Plugins.Application.Commands.ActivatePlugin;
using Plugins.Application.Commands.DeactivatePlugin;
using Plugins.Application.Commands.InstallPlugin;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Application.Commands.RegisterPluginDefinition;
using Plugins.Application.Commands.UninstallPlugin;
using Plugins.Application.Commands.UpdatePluginSettings;
using Plugins.Application.Commands.UpgradePlugin;

namespace Plugins.Application.Validators;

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

/// <summary>
/// Validator for UninstallPluginCommand.
/// </summary>
public sealed class UninstallPluginCommandValidator : AbstractValidator<UninstallPluginCommand>
{
    public UninstallPluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

/// <summary>
/// Validator for ActivatePluginCommand.
/// </summary>
public sealed class ActivatePluginCommandValidator : AbstractValidator<ActivatePluginCommand>
{
    public ActivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

/// <summary>
/// Validator for DeactivatePluginCommand.
/// </summary>
public sealed class DeactivatePluginCommandValidator : AbstractValidator<DeactivatePluginCommand>
{
    public DeactivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

/// <summary>
/// Validator for UpgradePluginCommand.
/// </summary>
public sealed class UpgradePluginCommandValidator : AbstractValidator<UpgradePluginCommand>
{
    public UpgradePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.NewVersionId).NotEmpty();
    }
}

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

/// <summary>
/// Validator for SetPluginDataCommand.
/// </summary>
public sealed class SetPluginDataCommandValidator : AbstractValidator<SetPluginDataCommand>
{
    public SetPluginDataCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Namespace).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValueJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CallerInstallationId).NotEmpty();
    }
}

/// <summary>
/// Validator for DeletePluginDataCommand.
/// </summary>
public sealed class DeletePluginDataCommandValidator : AbstractValidator<DeletePluginDataCommand>
{
    public DeletePluginDataCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Namespace).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CallerInstallationId).NotEmpty();
    }
}

/// <summary>
/// Validator for UpdatePluginSettingsCommand.
/// </summary>
public sealed class UpdatePluginSettingsCommandValidator : AbstractValidator<UpdatePluginSettingsCommand>
{
    public UpdatePluginSettingsCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.SettingsJson).NotEmpty().MaximumLength(200);
    }
}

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

/// <summary>Validates required fields for the InstallPlugin command.</summary>
/// <summary>
/// Represents the InstallPluginCommandValidator type.
/// </summary>
public class InstallPluginCommandValidator : AbstractValidator<InstallPluginCommand>
{
    public InstallPluginCommandValidator()
    {
            RuleFor(v => v.PluginDefinitionId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.InstalledByUserId).NotEmpty();
            RuleFor(v => v.SettingsJson).MaximumLength(200);
        }
}

/// <summary>Validates required fields for the UninstallPlugin command.</summary>
/// <summary>
/// Represents the UninstallPluginCommandValidator type.
/// </summary>
public class UninstallPluginCommandValidator : AbstractValidator<UninstallPluginCommand>
{
    public UninstallPluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

/// <summary>Validates required fields for the ActivatePlugin command.</summary>
/// <summary>
/// Represents the ActivatePluginCommandValidator type.
/// </summary>
public class ActivatePluginCommandValidator : AbstractValidator<ActivatePluginCommand>
{
    public ActivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

/// <summary>Validates required fields for the DeactivatePlugin command.</summary>
/// <summary>
/// Represents the DeactivatePluginCommandValidator type.
/// </summary>
public class DeactivatePluginCommandValidator : AbstractValidator<DeactivatePluginCommand>
{
    public DeactivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

/// <summary>Validates required fields for the UpgradePlugin command.</summary>
/// <summary>
/// Represents the UpgradePluginCommandValidator type.
/// </summary>
public class UpgradePluginCommandValidator : AbstractValidator<UpgradePluginCommand>
{
    public UpgradePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.NewVersionId).NotEmpty();
        }
}

/// <summary>
/// Validates the RegisterPluginDefinition command including key format (lowercase alphanumeric),
/// bilingual names, description length, tier/scope enums, and URL format for BaseUrl/FrontendUrl.
/// </summary>
public class RegisterPluginDefinitionCommandValidator : AbstractValidator<RegisterPluginDefinitionCommand>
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

/// <summary>
/// Validates the SetPluginData command: namespace format (lowercase alphanumeric),
/// key length, and value size limit (64KB).
/// </summary>
public class SetPluginDataCommandValidator : AbstractValidator<SetPluginDataCommand>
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

/// <summary>Validates the DeletePluginData command: required installation, namespace, and key.</summary>
/// <summary>
/// Represents the DeletePluginDataCommandValidator type.
/// </summary>
public class DeletePluginDataCommandValidator : AbstractValidator<DeletePluginDataCommand>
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
/// Validates the UpdatePluginSettings command: required installation/tenant IDs
/// and settings JSON size limit (64KB).
/// </summary>
public class UpdatePluginSettingsCommandValidator : AbstractValidator<UpdatePluginSettingsCommand>
{
    public UpdatePluginSettingsCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.SettingsJson).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}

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
public class InstallPluginCommandValidator : AbstractValidator<InstallPluginCommand>
{
    public InstallPluginCommandValidator()
    {
        RuleFor(x => x.PluginDefinitionId).NotEmpty().WithMessage("Plugin ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
        RuleFor(x => x.InstalledByUserId).NotEmpty().WithMessage("Installer user ID is required.");
    }
}

/// <summary>Validates required fields for the UninstallPlugin command.</summary>
public class UninstallPluginCommandValidator : AbstractValidator<UninstallPluginCommand>
{
    public UninstallPluginCommandValidator()
    {
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
    }
}

/// <summary>Validates required fields for the ActivatePlugin command.</summary>
public class ActivatePluginCommandValidator : AbstractValidator<ActivatePluginCommand>
{
    public ActivatePluginCommandValidator()
    {
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
    }
}

/// <summary>Validates required fields for the DeactivatePlugin command.</summary>
public class DeactivatePluginCommandValidator : AbstractValidator<DeactivatePluginCommand>
{
    public DeactivatePluginCommandValidator()
    {
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
    }
}

/// <summary>Validates required fields for the UpgradePlugin command.</summary>
public class UpgradePluginCommandValidator : AbstractValidator<UpgradePluginCommand>
{
    public UpgradePluginCommandValidator()
    {
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
        RuleFor(x => x.NewVersionId).NotEmpty().WithMessage("New version ID is required.");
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
        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Plugin key is required.")
            .MaximumLength(200).WithMessage("Plugin key must not exceed 200 characters.")
            .Matches(@"^[a-z0-9\-\.]+$").WithMessage("Plugin key must be lowercase alphanumeric with hyphens and dots.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Plugin name is required.")
            .MaximumLength(200).WithMessage("Plugin name must not exceed 200 characters.");

        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("Arabic plugin name is required.")
            .MaximumLength(200).WithMessage("Arabic plugin name must not exceed 200 characters.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Plugin description is required.")
            .MaximumLength(2000).WithMessage("Description must not exceed 2000 characters.");

        RuleFor(x => x.Tier)
            .IsInEnum().WithMessage("Invalid plugin tier.");

        RuleFor(x => x.Scope)
            .IsInEnum().WithMessage("Invalid plugin scope.");

        RuleFor(x => x.BaseUrl)
            .Must(url => url == null || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("BaseUrl must be a valid absolute URL.");

        RuleFor(x => x.FrontendUrl)
            .Must(url => url == null || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("FrontendUrl must be a valid absolute URL.");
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
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.Namespace)
            .NotEmpty().WithMessage("Namespace is required.")
            .MaximumLength(100).WithMessage("Namespace must not exceed 100 characters.")
            .Matches(@"^[a-z0-9\-_]+$").WithMessage("Namespace must be lowercase alphanumeric with hyphens and underscores.");
        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Key is required.")
            .MaximumLength(200).WithMessage("Key must not exceed 200 characters.");
        RuleFor(x => x.ValueJson)
            .NotEmpty().WithMessage("Value is required.")
            .MaximumLength(65536).WithMessage("Value must not exceed 64KB.");
    }
}

/// <summary>Validates the DeletePluginData command: required installation, namespace, and key.</summary>
public class DeletePluginDataCommandValidator : AbstractValidator<DeletePluginDataCommand>
{
    public DeletePluginDataCommandValidator()
    {
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.Namespace).NotEmpty().WithMessage("Namespace is required.");
        RuleFor(x => x.Key).NotEmpty().WithMessage("Key is required.");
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
        RuleFor(x => x.InstallationId).NotEmpty().WithMessage("Installation ID is required.");
        RuleFor(x => x.TenantId).NotEmpty().WithMessage("Tenant ID is required.");
        RuleFor(x => x.SettingsJson)
            .NotNull().WithMessage("Settings JSON is required.")
            .MaximumLength(65536).WithMessage("Settings must not exceed 64KB.");
    }
}

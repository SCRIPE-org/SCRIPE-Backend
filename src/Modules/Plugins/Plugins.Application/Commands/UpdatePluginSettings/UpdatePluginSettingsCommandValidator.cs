using FluentValidation;

namespace Plugins.Application.Commands.UpdatePluginSettings;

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

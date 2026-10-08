using FluentValidation;

namespace Plugins.Application.Commands.UpdatePluginSettings;

/// <summary>
/// Validator for UpdatePluginSettingsCommandValidator.
/// </summary>
public sealed class UpdatePluginSettingsCommandValidator : AbstractValidator<UpdatePluginSettingsCommand>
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

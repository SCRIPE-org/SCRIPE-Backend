using FluentValidation;

namespace Plugins.Application.Commands.ActivatePlugin;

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

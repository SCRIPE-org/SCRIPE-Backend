using FluentValidation;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>
/// Validator for ActivatePluginCommandValidator.
/// </summary>
public sealed class ActivatePluginCommandValidator : AbstractValidator<ActivatePluginCommand>
{
    public ActivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

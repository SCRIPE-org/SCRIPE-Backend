using FluentValidation;

namespace Plugins.Application.Commands.DeactivatePlugin;

/// <summary>
/// Validator for DeactivatePluginCommandValidator.
/// </summary>
public sealed class DeactivatePluginCommandValidator : AbstractValidator<DeactivatePluginCommand>
{
    public DeactivatePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

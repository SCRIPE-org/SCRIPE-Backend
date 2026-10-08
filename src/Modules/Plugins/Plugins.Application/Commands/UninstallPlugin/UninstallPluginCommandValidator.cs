using FluentValidation;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>
/// Validator for UninstallPluginCommandValidator.
/// </summary>
public sealed class UninstallPluginCommandValidator : AbstractValidator<UninstallPluginCommand>
{
    public UninstallPluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
        }
}

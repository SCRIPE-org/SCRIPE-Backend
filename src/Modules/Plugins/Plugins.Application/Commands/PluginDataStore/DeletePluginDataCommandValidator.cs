using FluentValidation;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Validator for DeletePluginDataCommandValidator.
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

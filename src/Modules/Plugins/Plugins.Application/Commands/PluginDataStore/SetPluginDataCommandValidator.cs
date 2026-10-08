using FluentValidation;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Validator for SetPluginDataCommandValidator.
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

using FluentValidation;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

/// <summary>
/// Validator for ExchangePluginTokenCommandValidator.
/// </summary>
public sealed class ExchangePluginTokenCommandValidator : AbstractValidator<ExchangePluginTokenCommand>
{
    public ExchangePluginTokenCommandValidator()
    {
            RuleFor(v => v.ApiKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.InstallationId).NotEmpty();
        }
}

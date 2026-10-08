using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ConfigureTenantGateway;

/// <summary>
/// Validator for ConfigureTenantGatewayCommand.
/// </summary>
public sealed class ConfigureTenantGatewayCommandValidator : AbstractValidator<ConfigureTenantGatewayCommand>
{
    public ConfigureTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.ApiKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SecretKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.WebhookSecret).MaximumLength(200).When(v => v.WebhookSecret != null);
            RuleFor(v => v.DisplayLabel).MaximumLength(200).When(v => v.DisplayLabel != null);
    }
}

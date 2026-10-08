using FluentValidation;

namespace Entitlements.Application.Commands.Billing.ConfigureTenantGateway;

/// <summary>
/// Validator for ConfigureTenantGatewayCommandValidator.
/// </summary>
public sealed class ConfigureTenantGatewayCommandValidator : AbstractValidator<ConfigureTenantGatewayCommand>
{
    public ConfigureTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.GatewayType).NotNull();
            RuleFor(v => v.ApiKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SecretKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.WebhookSecret).MaximumLength(200);
            RuleFor(v => v.MerchantId).MaximumLength(200);
            RuleFor(v => v.DisplayLabel).MaximumLength(200);
            RuleFor(v => v.IsTestMode).NotNull();
        }
}

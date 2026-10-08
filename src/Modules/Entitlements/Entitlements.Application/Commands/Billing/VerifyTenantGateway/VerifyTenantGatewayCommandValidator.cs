using FluentValidation;

namespace Entitlements.Application.Commands.Billing.VerifyTenantGateway;

/// <summary>
/// Validator for VerifyTenantGatewayCommandValidator.
/// </summary>
public sealed class VerifyTenantGatewayCommandValidator : AbstractValidator<VerifyTenantGatewayCommand>
{
    public VerifyTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.GatewayType).NotNull();
        }
}

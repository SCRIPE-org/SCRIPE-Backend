using FluentValidation;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Validator for RemoveTenantGatewayCommandValidator.
/// </summary>
public sealed class RemoveTenantGatewayCommandValidator : AbstractValidator<RemoveTenantGatewayCommand>
{
    public RemoveTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.GatewayType).NotNull();
        }
}

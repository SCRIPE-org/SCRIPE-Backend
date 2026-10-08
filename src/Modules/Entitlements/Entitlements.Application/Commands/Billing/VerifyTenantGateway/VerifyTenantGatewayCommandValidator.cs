using FluentValidation;

namespace Entitlements.Application.Commands.Billing.VerifyTenantGateway;

/// <summary>
/// Validator for VerifyTenantGatewayCommand.
/// </summary>
public sealed class VerifyTenantGatewayCommandValidator : AbstractValidator<VerifyTenantGatewayCommand>
{
    public VerifyTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

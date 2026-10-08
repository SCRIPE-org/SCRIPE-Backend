using FluentValidation;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Validator for RemoveTenantGatewayCommand.
/// </summary>
public sealed class RemoveTenantGatewayCommandValidator : AbstractValidator<RemoveTenantGatewayCommand>
{
    public RemoveTenantGatewayCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

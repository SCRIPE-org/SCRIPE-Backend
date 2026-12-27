using FluentValidation;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;

/// <summary>
/// Validator for SelfServiceSubscribeCommand.
/// </summary>
public sealed class SelfServiceSubscribeCommandValidator
    : AbstractValidator<SelfServiceSubscribeCommand>
{
    public SelfServiceSubscribeCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.CustomerAccountId).NotEmpty();
        RuleFor(v => v.PlanName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
    }
}

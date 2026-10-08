using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateBillingPortal;

/// <summary>
/// Validator for CreateBillingPortalCommandValidator.
/// </summary>
public sealed class CreateBillingPortalCommandValidator : AbstractValidator<CreateBillingPortalCommand>
{
    public CreateBillingPortalCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReturnUrl).NotEmpty().MaximumLength(200);
        }
}

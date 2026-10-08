using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateBillingPortal;

/// <summary>
/// Validator for CreateBillingPortalCommand.
/// </summary>
public sealed class CreateBillingPortalCommandValidator : AbstractValidator<CreateBillingPortalCommand>
{
    public CreateBillingPortalCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.ReturnUrl).NotEmpty().MaximumLength(200);
    }
}

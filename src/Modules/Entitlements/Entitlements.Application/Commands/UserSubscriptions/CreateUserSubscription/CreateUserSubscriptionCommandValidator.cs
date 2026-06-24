using Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;

/// <summary>
/// Defines utility methods and parameters for the Create User Subscription Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class CreateUserSubscriptionCommandValidator
    : AbstractValidator<CreateUserSubscriptionCommand>
{
    public CreateUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.userId"] }]);

        RuleFor(x => x.TenantPlanId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.planId"] }]);

        RuleFor(x => x.Notes)
            .MaximumLength(1000)
            .WithMessage(l["validation.maxLength", new { field = l["fields.notes"], max = 1000 }])
            .When(x => x.Notes != null);
    }
}

using Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;

/// <summary>
/// Defines utility methods and parameters for the Cancel User Subscription Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class CancelUserSubscriptionCommandValidator
    : AbstractValidator<CancelUserSubscriptionCommand>
{
    public CancelUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .WithMessage(l["validation.maxLength", new { field = l["fields.reason"], max = 500 }])
            .When(x => x.Reason != null);
    }
}

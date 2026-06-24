using Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;

/// <summary>
/// Defines utility methods and parameters for the Renew User Subscription Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class RenewUserSubscriptionCommandValidator
    : AbstractValidator<RenewUserSubscriptionCommand>
{
    public RenewUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}

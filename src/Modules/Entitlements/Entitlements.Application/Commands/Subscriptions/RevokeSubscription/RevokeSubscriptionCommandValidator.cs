using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.RevokeSubscription;

/// <summary>Validates RevokeSubscriptionCommand inputs.</summary>
/// <summary>
/// Represents the RevokeSubscriptionCommandValidator type.
/// </summary>
public sealed class RevokeSubscriptionCommandValidator : AbstractValidator<RevokeSubscriptionCommand>
{
    public RevokeSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.SubscriptionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.subscriptionId"] }]);
    }
}

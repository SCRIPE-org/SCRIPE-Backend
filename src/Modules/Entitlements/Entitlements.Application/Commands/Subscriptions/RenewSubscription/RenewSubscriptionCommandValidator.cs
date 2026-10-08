using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.RenewSubscription;

/// <summary>Validates RenewSubscriptionCommand inputs.</summary>
/// <summary>
/// Represents the RenewSubscriptionCommandValidator type.
/// </summary>
public sealed class RenewSubscriptionCommandValidator : AbstractValidator<RenewSubscriptionCommand>
{
    public RenewSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.NewType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }])
            .Must(t => t != SubscriptionType.Trial)
            .WithMessage(l["subscription.cannotRenewAsTrial"]);
    }
}

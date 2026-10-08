using Core.Application.Localization;
using Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;

/// <summary>
/// Validator for RenewUserSubscriptionCommand.
/// </summary>
public sealed class RenewUserSubscriptionCommandValidator : AbstractValidator<RenewUserSubscriptionCommand>
{
    public RenewUserSubscriptionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

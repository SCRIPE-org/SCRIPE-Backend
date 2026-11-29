using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.RevokeSubscription;

/// <summary>
/// Validator for RevokeSubscriptionCommand.
/// </summary>
public sealed class RevokeSubscriptionCommandValidator
    : AbstractValidator<RevokeSubscriptionCommand>
{
    public RevokeSubscriptionCommandValidator()
    {
        RuleFor(v => v.SubscriptionId).NotEmpty();
    }
}

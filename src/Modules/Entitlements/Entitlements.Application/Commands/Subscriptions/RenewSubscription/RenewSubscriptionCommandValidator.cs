using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.RenewSubscription;

/// <summary>
/// Validator for RenewSubscriptionCommand.
/// </summary>
public sealed class RenewSubscriptionCommandValidator : AbstractValidator<RenewSubscriptionCommand>
{
    public RenewSubscriptionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

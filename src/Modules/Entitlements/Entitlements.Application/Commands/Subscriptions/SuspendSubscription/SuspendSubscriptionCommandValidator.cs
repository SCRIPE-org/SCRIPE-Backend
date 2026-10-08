using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.SuspendSubscription;

/// <summary>
/// Validator for SuspendSubscriptionCommand.
/// </summary>
public sealed class SuspendSubscriptionCommandValidator : AbstractValidator<SuspendSubscriptionCommand>
{
    public SuspendSubscriptionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}

using Core.Application.Localization;
using Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;

/// <summary>
/// Validator for CancelUserSubscriptionCommand.
/// </summary>
public sealed class CancelUserSubscriptionCommandValidator : AbstractValidator<CancelUserSubscriptionCommand>
{
    public CancelUserSubscriptionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

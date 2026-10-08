using Core.Application.Localization;
using Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;

/// <summary>
/// Validator for CreateUserSubscriptionCommand.
/// </summary>
public sealed class CreateUserSubscriptionCommandValidator : AbstractValidator<CreateUserSubscriptionCommand>
{
    public CreateUserSubscriptionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.TenantPlanId).NotEmpty();
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
            RuleFor(v => v.PromotionCode).MaximumLength(200).When(v => v.PromotionCode != null);
    }
}

using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ResumeSubscription;

/// <summary>Validates ResumeSubscriptionCommand inputs.</summary>
/// <summary>
/// Represents the ResumeSubscriptionCommandValidator type.
/// </summary>
public sealed class ResumeSubscriptionCommandValidator : AbstractValidator<ResumeSubscriptionCommand>
{
    public ResumeSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.OverrideType)
            .IsInEnum()
            .When(x => x.OverrideType.HasValue)
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }]);
    }
}

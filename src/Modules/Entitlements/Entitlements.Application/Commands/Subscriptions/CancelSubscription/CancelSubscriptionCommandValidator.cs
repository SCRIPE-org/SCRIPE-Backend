using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.CancelSubscription;

/// <summary>Validates CancelSubscriptionCommand inputs.</summary>
/// <summary>
/// Represents the CancelSubscriptionCommandValidator type.
/// </summary>
public sealed class CancelSubscriptionCommandValidator : AbstractValidator<CancelSubscriptionCommand>
{
    public CancelSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .WithMessage(l["validation.maxLength", new { field = l["fields.reason"], max = 500 }]);

        RuleFor(x => x.RefundType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.refundType"] }]);

        RuleFor(x => x.CustomRefundAmount)
            .GreaterThan(0)
            .When(x => x.CustomRefundAmount.HasValue)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.refundAmount"] }]);
    }
}

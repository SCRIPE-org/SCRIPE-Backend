using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.SuspendSubscription;

/// <summary>Validates SuspendSubscriptionCommand inputs.</summary>
/// <summary>
/// Represents the SuspendSubscriptionCommandValidator type.
/// </summary>
public sealed class SuspendSubscriptionCommandValidator : AbstractValidator<SuspendSubscriptionCommand>
{
    public SuspendSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.reason"] }])
            .MinimumLength(3)
            .WithMessage(l["validation.minLength", new { field = l["fields.reason"], min = 3 }])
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

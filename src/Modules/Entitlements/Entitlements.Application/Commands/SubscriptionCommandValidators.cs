using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands;

// ═══════════════════════════════════════════════════════════════
// G1: FluentValidation for all subscription commands.
// Runs automatically via the AstraFlow ValidationBehavior pipeline.
// ═══════════════════════════════════════════════════════════════

/// <summary>Validates AssignEditionCommand inputs.</summary>
public sealed class AssignEditionCommandValidator : AbstractValidator<AssignEditionCommand>
{
    public AssignEditionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.Type)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }]);

        RuleFor(x => x.ExpiryBehavior)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.expiryBehavior"] }]);

        RuleFor(x => x.Currency)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.currency"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);

        RuleFor(x => x.EndDate)
            .GreaterThan(DateTime.UtcNow)
            .When(x => x.EndDate.HasValue)
            .WithMessage(l["validation.futureDate", new { field = l["fields.endDate"] }]);
    }
}

/// <summary>Validates AssignEditionSelfServiceCommand inputs.</summary>
public sealed class AssignEditionSelfServiceCommandValidator 
    : AbstractValidator<AssignEditionSelfServiceCommand>
{
    public AssignEditionSelfServiceCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.Currency)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.currency"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);
    }
}

/// <summary>Validates ChangeEditionCommand inputs.</summary>
public sealed class ChangeEditionCommandValidator : AbstractValidator<ChangeEditionCommand>
{
    public ChangeEditionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.NewEditionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.editionId"] }]);

        RuleFor(x => x.NewType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }]);

        RuleFor(x => x.ExpiryBehavior)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.expiryBehavior"] }]);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithMessage(l["validation.maxLength", new { field = l["fields.promoCode"], max = 50 }]);
    }
}

/// <summary>Validates RenewSubscriptionCommand inputs.</summary>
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

/// <summary>Validates ConvertTrialCommand inputs.</summary>
public sealed class ConvertTrialCommandValidator : AbstractValidator<ConvertTrialCommand>
{
    public ConvertTrialCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.NewType)
            .IsInEnum()
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.subscriptionType"] }])
            .Must(t => t != SubscriptionType.Trial)
            .WithMessage(l["subscription.cannotConvertToTrial"]);
    }
}

/// <summary>Validates SuspendSubscriptionCommand inputs.</summary>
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

/// <summary>Validates ResumeSubscriptionCommand inputs.</summary>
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

/// <summary>Validates CancelSubscriptionCommand inputs.</summary>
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

/// <summary>Validates RevokeSubscriptionCommand inputs.</summary>
public sealed class RevokeSubscriptionCommandValidator : AbstractValidator<RevokeSubscriptionCommand>
{
    public RevokeSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.SubscriptionId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.subscriptionId"] }]);
    }
}

using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands;

// ─────────────────────────────────────────────────────────────────────────────
//  CREATE USER SUBSCRIPTION
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CreateUserSubscriptionCommandValidator
    : AbstractValidator<CreateUserSubscriptionCommand>
{
    public CreateUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.userId"] }]);

        RuleFor(x => x.TenantPlanId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.planId"] }]);

        RuleFor(x => x.Notes)
            .MaximumLength(1000)
            .WithMessage(l["validation.maxLength", new { field = l["fields.notes"], max = 1000 }])
            .When(x => x.Notes != null);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  CANCEL USER SUBSCRIPTION
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CancelUserSubscriptionCommandValidator
    : AbstractValidator<CancelUserSubscriptionCommand>
{
    public CancelUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .WithMessage(l["validation.maxLength", new { field = l["fields.reason"], max = 500 }])
            .When(x => x.Reason != null);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  RENEW USER SUBSCRIPTION
// ─────────────────────────────────────────────────────────────────────────────

public sealed class RenewUserSubscriptionCommandValidator
    : AbstractValidator<RenewUserSubscriptionCommand>
{
    public RenewUserSubscriptionCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}

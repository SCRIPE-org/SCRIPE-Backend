using Core.Application.Localization;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands;

// ─────────────────────────────────────────────────────────────────────────────
//  CREATE TENANT PLAN
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CreateTenantPlanCommandValidator : AbstractValidator<CreateTenantPlanCommand>
{
    public CreateTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.name"] }])
            .MaximumLength(200)
            .WithMessage(l["validation.maxLength", new { field = l["fields.name"], max = 200 }]);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .WithMessage(l["validation.maxLength", new { field = l["fields.description"], max = 1000 }])
            .When(x => x.Description != null);

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.price"] }]);

        // GAP-5: Free billing cycle must have Price == 0
        RuleFor(x => x.Price)
            .Equal(0)
            .When(x => x.BillingCycle.Equals(nameof(PlanBillingCycle.Free), StringComparison.OrdinalIgnoreCase))
            .WithMessage(l["validation.freePlanMustHaveZeroPrice"]);

        RuleFor(x => x.Currency)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.currency"] }])
            .Length(3)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.currency"] }]);

        RuleFor(x => x.BillingCycle)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.billingCycle"] }])
            .Must(v => Enum.TryParse<PlanBillingCycle>(v, ignoreCase: true, out _))
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.billingCycle"] }]);

        RuleFor(x => x.MaxUsers)
            .GreaterThanOrEqualTo(-1)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.maxUsers"] }]);

        RuleFor(x => x.TrialDays)
            .GreaterThanOrEqualTo(0)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.trialDays"] }])
            .LessThanOrEqualTo(365)
            .WithMessage(l["validation.maxLength", new { field = l["fields.trialDays"], max = 365 }]);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  UPDATE TENANT PLAN
// ─────────────────────────────────────────────────────────────────────────────

public sealed class UpdateTenantPlanCommandValidator : AbstractValidator<UpdateTenantPlanCommand>
{
    public UpdateTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.name"] }])
            .MaximumLength(200)
            .WithMessage(l["validation.maxLength", new { field = l["fields.name"], max = 200 }]);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .WithMessage(l["validation.maxLength", new { field = l["fields.description"], max = 1000 }])
            .When(x => x.Description != null);

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.price"] }]);

        // GAP-5: Free billing cycle must have Price == 0
        RuleFor(x => x.Price)
            .Equal(0)
            .When(x => x.BillingCycle.Equals(nameof(PlanBillingCycle.Free), StringComparison.OrdinalIgnoreCase))
            .WithMessage(l["validation.freePlanMustHaveZeroPrice"]);

        RuleFor(x => x.Currency)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.currency"] }])
            .Length(3)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.currency"] }]);

        RuleFor(x => x.BillingCycle)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.billingCycle"] }])
            .Must(v => Enum.TryParse<PlanBillingCycle>(v, ignoreCase: true, out _))
            .WithMessage(l["validation.invalidEnum", new { field = l["fields.billingCycle"] }]);

        RuleFor(x => x.MaxUsers)
            .GreaterThanOrEqualTo(-1)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.maxUsers"] }]);

        RuleFor(x => x.TrialDays)
            .GreaterThanOrEqualTo(0)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.trialDays"] }])
            .LessThanOrEqualTo(365)
            .WithMessage(l["validation.maxLength", new { field = l["fields.trialDays"], max = 365 }]);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  DELETE TENANT PLAN
// ─────────────────────────────────────────────────────────────────────────────

public sealed class DeleteTenantPlanCommandValidator : AbstractValidator<DeleteTenantPlanCommand>
{
    public DeleteTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.id"] }]);

        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}

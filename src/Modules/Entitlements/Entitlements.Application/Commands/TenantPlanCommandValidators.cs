using Core.Application.Localization;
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
            .MaximumLength(2000)
            .WithMessage(l["validation.maxLength", new { field = l["fields.description"], max = 2000 }])
            .When(x => x.Description != null);

        RuleFor(x => x.Tagline)
            .MaximumLength(200)
            .When(x => x.Tagline != null);

        RuleFor(x => x.MaxUsers)
            .GreaterThanOrEqualTo(-1)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.maxUsers"] }]);

        RuleFor(x => x.TrialDays)
            .GreaterThanOrEqualTo(0)
            .WithMessage(l["validation.positiveNumber", new { field = l["fields.trialDays"] }])
            .LessThanOrEqualTo(365)
            .WithMessage(l["validation.maxLength", new { field = l["fields.trialDays"], max = 365 }]);

        RuleFor(x => x.GracePeriodDays)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(90);

        RuleFor(x => x.TierLevel)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(100);

        RuleForEach(x => x.Prices).ChildRules(price =>
        {
            price.RuleFor(p => p.Currency).NotEmpty().Length(3);
            price.RuleFor(p => p.BillingCycle).NotEmpty();
            price.RuleFor(p => p.Amount).GreaterThanOrEqualTo(0);
        }).When(x => x.Prices != null);

        RuleForEach(x => x.Features).ChildRules(feat =>
        {
            feat.RuleFor(f => f.FeatureDefinitionId).NotEmpty();
            feat.RuleFor(f => f.Value).NotEmpty().MaximumLength(500);
        }).When(x => x.Features != null);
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
            .MaximumLength(2000)
            .When(x => x.Description != null);

        RuleFor(x => x.MaxUsers)
            .GreaterThanOrEqualTo(-1)
            .WithMessage(l["validation.invalidValue", new { field = l["fields.maxUsers"] }]);

        RuleFor(x => x.TrialDays)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(365);

        RuleFor(x => x.GracePeriodDays)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(90);

        RuleForEach(x => x.Prices).ChildRules(price =>
        {
            price.RuleFor(p => p.Currency).NotEmpty().Length(3);
            price.RuleFor(p => p.BillingCycle).NotEmpty();
            price.RuleFor(p => p.Amount).GreaterThanOrEqualTo(0);
        }).When(x => x.Prices != null);

        RuleForEach(x => x.Features).ChildRules(feat =>
        {
            feat.RuleFor(f => f.FeatureDefinitionId).NotEmpty();
            feat.RuleFor(f => f.Value).NotEmpty().MaximumLength(500);
        }).When(x => x.Features != null);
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

// ─────────────────────────────────────────────────────────────────────────────
//  PUBLISH TENANT PLAN
// ─────────────────────────────────────────────────────────────────────────────

public sealed class PublishTenantPlanCommandValidator : AbstractValidator<PublishTenantPlanCommand>
{
    public PublishTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.ChangeNotes).MaximumLength(2000).When(x => x.ChangeNotes != null);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  ARCHIVE TENANT PLAN
// ─────────────────────────────────────────────────────────────────────────────

public sealed class ArchiveTenantPlanCommandValidator : AbstractValidator<ArchiveTenantPlanCommand>
{
    public ArchiveTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

using Core.Application.Localization;
using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;

/// <summary>
/// Validator for CreateTenantPlanCommand.
/// </summary>
public sealed class CreateTenantPlanCommandValidator : AbstractValidator<CreateTenantPlanCommand>
{
    public CreateTenantPlanCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).MaximumLength(200).When(v => v.DisplayNameEn != null);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200).When(v => v.DisplayNameAr != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.Tagline).MaximumLength(200).When(v => v.Tagline != null);
            RuleFor(v => v.BadgeText).MaximumLength(200).When(v => v.BadgeText != null);
            RuleFor(v => v.Color).MaximumLength(200).When(v => v.Color != null);
            RuleFor(v => v.IconName).MaximumLength(200).When(v => v.IconName != null);
    }
}

using Core.Application.Localization;
using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;

/// <summary>
/// Validator for PublishTenantPlanCommand.
/// </summary>
public sealed class PublishTenantPlanCommandValidator : AbstractValidator<PublishTenantPlanCommand>
{
    public PublishTenantPlanCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.ChangeNotes).MaximumLength(2000).When(v => v.ChangeNotes != null);
    }
}

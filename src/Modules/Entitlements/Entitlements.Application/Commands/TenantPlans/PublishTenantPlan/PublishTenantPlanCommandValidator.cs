using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;

/// <summary>
/// Defines utility methods and parameters for the Publish Tenant Plan Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class PublishTenantPlanCommandValidator : AbstractValidator<PublishTenantPlanCommand>
{
    public PublishTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.ChangeNotes).MaximumLength(2000).When(x => x.ChangeNotes != null);
    }
}

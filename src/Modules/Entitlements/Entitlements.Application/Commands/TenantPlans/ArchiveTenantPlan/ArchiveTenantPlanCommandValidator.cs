using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

/// <summary>
/// Defines utility methods and parameters for the Archive Tenant Plan Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class ArchiveTenantPlanCommandValidator : AbstractValidator<ArchiveTenantPlanCommand>
{
    public ArchiveTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

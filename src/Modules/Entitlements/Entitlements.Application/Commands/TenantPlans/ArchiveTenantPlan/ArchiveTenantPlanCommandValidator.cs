using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

/// <summary>
/// Defines the Archive Tenant Plan Command Validator type in the Entitlements module.
/// </summary>
public sealed class ArchiveTenantPlanCommandValidator : AbstractValidator<ArchiveTenantPlanCommand>
{
    public ArchiveTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

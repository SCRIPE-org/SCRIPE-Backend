using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

public sealed class ArchiveTenantPlanCommandValidator : AbstractValidator<ArchiveTenantPlanCommand>
{
    public ArchiveTenantPlanCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

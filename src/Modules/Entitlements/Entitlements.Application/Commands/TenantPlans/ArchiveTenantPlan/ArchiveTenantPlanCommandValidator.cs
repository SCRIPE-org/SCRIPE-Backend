using Core.Application.Localization;
using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

/// <summary>
/// Validator for ArchiveTenantPlanCommand.
/// </summary>
public sealed class ArchiveTenantPlanCommandValidator : AbstractValidator<ArchiveTenantPlanCommand>
{
    public ArchiveTenantPlanCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

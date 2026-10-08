using Core.Application.Localization;
using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;

/// <summary>
/// Validator for DeleteTenantPlanCommand.
/// </summary>
public sealed class DeleteTenantPlanCommandValidator : AbstractValidator<DeleteTenantPlanCommand>
{
    public DeleteTenantPlanCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}

using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;

/// <summary>
/// Defines the Delete Tenant Plan Command Validator type in the Entitlements module.
/// </summary>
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
